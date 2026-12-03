using System;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class GameplayPolishTools
    {
        public const string Output = "Logs/GameplayPolish";
        private static UITheme theme;
        static GameplayPolishTools() => EditorApplication.update += Poll;
        private static void Poll()
        {
            const string request = "GameplayPolish.request";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request))
                return;
            try
            {
                string command = File.ReadAllText(request).Trim();
                File.Delete(request);
                if (command == "apply")
                    Apply();
                if (command == "verify")
                    GameplayPolishVerification.Begin();
                if (command == "verify-monsters")
                    MonsterSpriteVerification.Begin();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/error.txt", error.ToString());
                Debug.LogException(error);
            }
        }
        public static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        public static void Ref(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        public static T Get<T>(UnityEngine.Object target, string field) where T : UnityEngine.Object
            => new SerializedObject(target).FindProperty(field).objectReferenceValue as T;

        [MenuItem("Tools/SpartaPlanet/Apply Gameplay Polish")]
        public static void Apply()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity")
                throw new InvalidOperationException("Open SampleScene first.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
            theme = AssetDatabase.LoadAssetAtPath<UITheme>("Assets/Settings/FrontierUI.asset");
            ImportSingle("UI_Title");
            ImportSingle("UI_Travel");
            ImportSingle("UI_Defeat");
            var sprites = ImportCombat();
            string[] names = { "Basic", "Explosive", "Chain" };
            string[] bullets = { "TurretBullet", "ExplosiveBullet", "ChainBullet" };
            for (int i = 0; i < names.Length; i++)
            {
                var effect = CreateImpact(names[i], sprites.Single(s => s.name == "Impact_" + names[i]), i);
                string path = "Assets/Prefabs/Bullet/" + bullets[i] + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var renderer = root.GetComponentInChildren<SpriteRenderer>();
                    renderer.sprite = sprites.Single(s => s.name == "Bullet_" + names[i]);
                    renderer.color = Color.white;
                    root.transform.localScale = Vector3.one * 0.35f;
                    var emitter = root.GetComponent<CImpactEmitter>() ?? root.AddComponent<CImpactEmitter>();
                    Ref(emitter, "prefab", effect);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            foreach (string kind in new[] { "Normal", "Heavy", "Splitter", "Fragment" })
            {
                string path = "Assets/Prefabs/Enemy/Monster_" + kind + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!root.GetComponent<CHealthBar>())
                        root.AddComponent<CHealthBar>();
                    root.transform.Find("HealthBar").gameObject.SetActive(false);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            var station = Find<DefenseBase>();
            if (!station.GetComponent<CHealthBar>())
                station.gameObject.AddComponent<CHealthBar>();
            foreach (var frame in UnityEngine.Object.FindObjectsByType<CUIFrame>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                frame.Refresh();
            ConfigureDrag();
            ConfigureFlow();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Output + "/applied.txt", "Gameplay art, pooled impacts, health bars, inventory drag and flow screens applied.");
        }

        private static Sprite ImportSingle(string name)
        {
            string path = "Assets/Sprites/" + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ImportCombat()
        {
            string path = "Assets/Sprites/Combat_Projectiles.png";
            ImportSingle("Combat_Projectiles");
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 256;
            importer.SaveAndReimport();
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects().ToDictionary(s => s.name, s => s.spriteID);
            var rects = new SpriteRect[6];
            string[] kinds = { "Basic", "Explosive", "Chain" };
            for (int i = 0; i < 6; i++)
            {
                string name = (i < 3 ? "Bullet_" : "Impact_") + kinds[i % 3];
                rects[i] = new SpriteRect
                {
                    name = name,
                    rect = new Rect(i % 3 * 512, i < 3 ? 512 : 0, 512, 512),
                    pivot = Vector2.one * 0.5f,
                    alignment = SpriteAlignment.Center,
                    spriteID = previous.TryGetValue(name, out GUID id) ? id : GUID.Generate()
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
        }

        private static CImpactEffect CreateImpact(string kind, Sprite sprite, int index)
        {
            string clipPath = "Assets/Settings/Impact_" + kind + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (!clip)
            {
                clip = new AnimationClip { name = "Impact_" + kind, frameRate = 30 };
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            float size = index == 1 ? 1.5f : 0.65f;
            foreach (string axis in new[] { "x", "y" })
                clip.SetCurve("Visual", typeof(Transform), "m_LocalScale." + axis,
                    new AnimationCurve(new Keyframe(0f, size * 0.3f), new Keyframe(0.12f, size), new Keyframe(0.45f, size * 1.25f)));
            clip.SetCurve("Visual", typeof(SpriteRenderer), "m_Color.a",
                new AnimationCurve(new Keyframe(0f, 0.9f), new Keyframe(0.1f, 1f), new Keyframe(0.45f, 0f)));
            string controllerPath = "Assets/Settings/Impact_" + kind + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (!controller)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var state = controller.layers[0].stateMachine.AddState("Impact");
                state.motion = clip;
                controller.layers[0].stateMachine.defaultState = state;
            }
            var root = new GameObject("Impact_" + kind);
            try
            {
                var visual = new GameObject("Visual").AddComponent<SpriteRenderer>();
                visual.transform.SetParent(root.transform, false);
                visual.sprite = sprite;
                visual.sortingOrder = 65;
                visual.sharedMaterial = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Bullet/TurretBullet.prefab").GetComponent<SpriteRenderer>().sharedMaterial;
                var animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                root.AddComponent<CImpactEffect>();
                return PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/Bullet/Impact_" + kind + ".prefab").GetComponent<CImpactEffect>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var existing = parent.Find(name);
            var rect = existing ? (RectTransform)existing : new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
        private static Image Picture(RectTransform rect, Sprite sprite, bool blocking)
        {
            var image = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = Color.white;
            image.raycastTarget = blocking;
            return image;
        }
        private static Text Label(string name, Transform parent, string text, Vector2 position, Vector2 size, int fontSize)
        {
            var rect = Rect(name, parent, position, size);
            var label = rect.GetComponent<Text>() ?? rect.gameObject.AddComponent<Text>();
            label.font = theme.Font;
            label.text = text;
            label.fontSize = fontSize;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }
        private static Button Button(string name, Transform parent, string text, Vector2 position)
        {
            var rect = Rect(name, parent, position, new Vector2(330, 56));
            var image = Picture(rect, theme.Frame(UIFrameKind.Amber), true);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 3f;
            var button = rect.GetComponent<Button>() ?? rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Label("Label", rect, text, Vector2.zero, new Vector2(310, 48), 23);
            return button;
        }
        private static RectTransform Overlay(string name, Transform parent, Sprite sprite)
        {
            var rect = Rect(name, parent, Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Picture(rect, sprite, true);
            return rect;
        }
        private static void ConfigureDrag()
        {
            var hud = Find<ArsenalHUD>();
            var ghost = Get<RectTransform>(hud, "dragGhost");
            ghost.sizeDelta = new Vector2(86, 105);
            ghost.pivot = new Vector2(0f, 1f);
            var icon = Picture(Rect("TurretIcon", ghost, new Vector2(0f, 10f), new Vector2(70, 70)), theme.TurretIcon(TurretKind.Basic), false);
            var label = Get<Text>(hud, "dragText");
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = Vector2.one * 0.5f;
            label.rectTransform.pivot = Vector2.one * 0.5f;
            label.rectTransform.anchoredPosition = new Vector2(0f, -34f);
            label.rectTransform.sizeDelta = new Vector2(84, 24);
            label.fontSize = 12;
            foreach (var graphic in ghost.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            var group = ghost.GetComponent<CanvasGroup>() ?? ghost.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            Ref(hud, "dragIcon", icon);
            Ref(hud, "theme", theme);
            ghost.gameObject.SetActive(false);
        }
        private static void ConfigureFlow()
        {
            var flow = Find<GameFlowManager>();
            if (!flow)
                flow = new GameObject("GameFlowManager").AddComponent<GameFlowManager>();
            Ref(flow, "saves", Find<SaveManager>());
            Ref(flow, "stages", Find<StageManager>());
            Ref(flow, "station", Find<DefenseBase>());
            Ref(flow, "construction", Find<TurretConstructionManager>());
            var root = GameObject.Find("GameFlowCanvas");
            if (!root)
                root = new GameObject("GameFlowCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = root.GetComponent<GameFlowHUD>() ?? root.AddComponent<GameFlowHUD>();
            Ref(hud, "flow", flow);
            var title = Overlay("Title", root.transform, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI_Title.png"));
            Ref(hud, "titlePanel", title.gameObject);
            Ref(hud, "newGame", Button("NewGame", title, "새로운 게임 시작", new Vector2(0f, -210f)));
            Ref(hud, "continueGame", Button("Continue", title, "불러오기", new Vector2(0f, -280f)));
            Ref(hud, "message", Label("Message", title, "", new Vector2(0f, -335f), new Vector2(700, 30), 17));
            var travel = Overlay("Travel", root.transform, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI_Travel.png"));
            Label("Status", travel, "새로운 행성으로 이동 중…", new Vector2(0f, -260f), new Vector2(650, 60), 30);
            Ref(hud, "travelPanel", travel.gameObject);
            var defeat = Overlay("Defeat", root.transform, null);
            defeat.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.8f);
            var panel = Rect("Panel", defeat, new Vector2(0, 20), new Vector2(850, 480));
            Picture(panel, AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI_Defeat.png"), true);
            Label("Title", panel, "기지가 파괴되었습니다", new Vector2(0f, 25f), new Vector2(600, 65), 34);
            Label("Description", panel, "새 탐사를 시작합니다. 모든 진행과 영구 강화가 초기화됩니다.", new Vector2(0f, -40f), new Vector2(680, 45), 18);
            Ref(hud, "restart", Button("Restart", panel, "스테이지 재시작", new Vector2(0f, -120f)));
            Ref(hud, "defeatPanel", defeat.gameObject);
            var confirm = Overlay("ConfirmNewGame", root.transform, null);
            confirm.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.93f);
            Label("Warning", confirm, "기존 진행과 영구 강화를 초기화하고 새 게임을 시작할까요?", new Vector2(0f, 80f), new Vector2(900, 65), 26);
            Ref(hud, "confirmNewGame", Button("Confirm", confirm, "초기화하고 시작", Vector2.zero));
            Ref(hud, "cancelNewGame", Button("Cancel", confirm, "취소", new Vector2(0f, -75f)));
            Ref(hud, "confirmPanel", confirm.gameObject);
            // Keep the authored gameplay scene editable; Awake/OnEnable choose the correct runtime screen.
            title.gameObject.SetActive(false);
            travel.gameObject.SetActive(false);
            defeat.gameObject.SetActive(false);
            confirm.gameObject.SetActive(false);
        }
    }
}
