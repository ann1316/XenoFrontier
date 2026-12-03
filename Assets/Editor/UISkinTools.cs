using System;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    /// <summary>Explicit scene/prefab authoring. The game does not recreate UI artwork at runtime.</summary>
    [InitializeOnLoad]
    public static class UISkinTools
    {
        public static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/UISkin"));
        private static UITheme theme;
        private static readonly string[] FrameNames = { "Panel", "Cyan", "Amber", "Violet", "Slot", "Selected", "Track", "Fill" };
        private static readonly string[] IconNames = { "Mineral", "ResearchSpecimen", "Mutation", "Base", "Basic", "Explosive", "Chain", "Slow", "Damage", "Speed", "Mining", "ExtraBullet" };

        static UISkinTools() => EditorApplication.update += Poll;

        private static void Poll()
        {
            const string request = "UISkin.request";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request))
                return;
            string command;
            try
            {
                command = File.ReadAllText(request).Trim();
                File.Delete(request);
            }
            catch (IOException)
            {
                return;
            }
            try
            {
                if (command == "apply") Apply();
                if (command == "verify") UISkinVerification.Begin();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Path.Combine(Output, "error.txt"), error.ToString());
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/SpartaPlanet/Apply Frontier UI Theme")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before styling the scene.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity")
                throw new InvalidOperationException("Open SampleScene before styling.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Path.Combine(Output, "Before-UI-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity"), true);
            foreach (Canvas canvas in FindAll<Canvas>())
                Undo.RegisterFullObjectHierarchyUndo(canvas.gameObject, "Apply Frontier UI theme");

            ImportArt();
            StyleSlotPrefab();
            StyleResearchPrefab();
            ConfigureCurrency();
            ConfigureStage();
            ConfigureArsenal();
            ConfigureResearch();
            ConfigureAuxiliary();
            ConfigureLabels();
            foreach (Canvas canvas in FindAll<Canvas>())
            {
                var scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1280, 720);
                    scaler.matchWidthOrHeight = 0.5f;
                }
                foreach (Text text in canvas.GetComponentsInChildren<Text>(true))
                {
                    text.font = theme.Font;
                    text.raycastTarget = false;
                    text.resizeTextForBestFit = true;
                    text.resizeTextMinSize = Mathf.Min(text.fontSize, 10);
                    text.resizeTextMaxSize = text.fontSize;
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(Output, "applied.txt"), "20 UI sprites, shared theme, Korean font, scene HUD, storage and upgrade tabs applied. Gameplay references preserved.");
        }

        private static T Find<T>() where T : UnityEngine.Object => UnityEngine.Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        private static T[] FindAll<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include);
        private static void Ref(UnityEngine.Object owner, string field, UnityEngine.Object value) => SupplyTools.Ref(owner, field, value);
        private static T Get<T>(UnityEngine.Object owner, string field) where T : UnityEngine.Object
            => (T)new SerializedObject(owner).FindProperty(field).objectReferenceValue;
        private static void Float(UnityEngine.Object owner, string field, float value)
        {
            var settings = new SerializedObject(owner);
            settings.FindProperty(field).floatValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var rect = parent.Find(name) as RectTransform;
            if (!rect)
                rect = ResearchTools.Rect(name, parent, x, y, w, h);
            Place(rect, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
        }

        private static CUIFrame Frame(Transform target, UIFrameKind kind, bool raycast = true)
        {
            var image = target.GetComponent<Image>() ?? target.gameObject.AddComponent<Image>();
            image.raycastTarget = raycast;
            var frame = target.GetComponent<CUIFrame>() ?? target.gameObject.AddComponent<CUIFrame>();
            Ref(frame, "theme", theme);
            Float(frame, "borderScale", 4f);
            frame.SetStyle(kind, Color.white);
            return frame;
        }

        private static Text TextAt(string name, Transform parent, float x, float y, float w, float h, string value, int size)
        {
            var rect = Rect(name, parent, x, y, w, h);
            var text = rect.GetComponent<Text>() ?? rect.gameObject.AddComponent<Text>();
            text.font = theme.Font;
            text.fontSize = size;
            text.fontStyle = size >= 17 ? FontStyle.Bold : FontStyle.Normal;
            text.text = value;
            text.color = new Color(0.92f, 0.96f, 1f);
            text.raycastTarget = false;
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static Button ButtonAt(string name, Transform parent, float x, float y, float w, float h, string label, UIFrameKind style)
        {
            var rect = Rect(name, parent, x, y, w, h);
            Frame(rect, style);
            var button = rect.GetComponent<Button>() ?? rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.8f, 1f, 1f);
            colors.pressedColor = new Color(0.6f, 0.8f, 0.9f);
            colors.disabledColor = new Color(0.4f, 0.44f, 0.5f);
            button.colors = colors;
            Text text = button.GetComponentInChildren<Text>(true);
            if (!text)
                text = TextAt("Label", rect, 10, 4, w - 20, h - 8, label, 14);
            Place(text.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(10, -4), new Vector2(w - 20, h - 8));
            text.font = theme.Font;
            text.text = label;
            text.fontSize = 14;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return button;
        }

        private static Image Icon(string name, Transform parent, int index, float x, float y, float size)
        {
            var rect = Rect(name, parent, x, y, size, size);
            var image = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
            image.sprite = theme.Icon(index);
            image.color = Color.white;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static Image Bar(string name, Transform parent, float x, float y, float w, Color color)
        {
            Frame(Rect(name + "Track", parent, x, y, w, 12), UIFrameKind.Track, false);
            var rect = Rect(name, parent, x + 3, y + 3, w - 6, 6);
            var fill = rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
            fill.sprite = theme.Frame(UIFrameKind.Fill);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0.6f;
            fill.color = color;
            fill.raycastTarget = false;
            return fill;
        }

        private static void ImportArt()
        {
            const string themePath = "Assets/Settings/FrontierUI.asset";
            theme = AssetDatabase.LoadAssetAtPath<UITheme>(themePath);
            if (!theme)
            {
                theme = ScriptableObject.CreateInstance<UITheme>();
                AssetDatabase.CreateAsset(theme, themePath);
            }
            foreach (string name in FrameNames.Concat(IconNames))
            {
                string path = "Assets/Sprites/UI_" + name + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100;
                importer.spriteBorder = FrameNames.Contains(name) ? Vector4.one * 44 : Vector4.zero;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.isReadable = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 512;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            var data = new SerializedObject(theme);
            data.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>("Assets/Sprites/NotoSansKR.ttf");
            foreach (var pair in new[] { ("frames", FrameNames), ("icons", IconNames) })
            {
                var array = data.FindProperty(pair.Item1);
                array.arraySize = pair.Item2.Length;
                for (int i = 0; i < pair.Item2.Length; i++)
                    array.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/UI_" + pair.Item2[i] + ".png");
            }
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void StyleSlotPrefab()
        {
            string path = "Assets/Prefabs/TurretInventorySlot.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                RectTransform rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(78, 88);
                Frame(rect, UIFrameKind.Slot);
                Ref(root.GetComponent<TurretInventorySlot>(), "theme", theme);
                Rect("Icon", rect, 15, 14, 48, 42).GetComponent<Image>().preserveAspect = true;
                TextAt("Type", rect, 5, 56, 68, 14, "+", 10).alignment = TextAnchor.MiddleCenter;
                TextAt("Grade", rect, 7, 3, 64, 16, "", 11);
                TextAt("State", rect, 4, 69, 70, 13, "", 10).alignment = TextAnchor.MiddleCenter;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void StyleResearchPrefab()
        {
            string path = "Assets/Prefabs/ResearchRow.prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var row = root.GetComponent<ResearchRow>();
                var rect = (RectTransform)root.transform;
                rect.sizeDelta = new Vector2(548, 88);
                Frame(rect, UIFrameKind.Slot);
                Ref(row, "theme", theme);
                Ref(row, "icon", Icon("Icon", rect, 8, 12, 20, 48));
                TextAt("Title", rect, 70, 10, 270, 25, "포탑 공격력  Lv.0", 17);
                TextAt("Description", rect, 70, 35, 274, 22, "전체 포탑 피해량 증가", 12);
                TextAt("Status", rect, 70, 61, 270, 18, "행성 이동 시 초기화", 11).color = new Color(0.6f, 0.78f, 0.85f);
                ButtonAt("Purchase", rect, 354, 24, 180, 42, "강화 · 20 광물", UIFrameKind.Amber);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigureCurrency()
        {
            CurrencyHUD hud = Find<CurrencyHUD>();
            Transform panel = Rect("ResourcePanel", hud.transform, 12, 12, 510, 58);
            panel.GetComponent<Image>().color = Color.clear;
            foreach (string child in new[] { "TopLine", "Title", "Subtitle" })
                panel.Find(child).gameObject.SetActive(false);
            var accounts = new SerializedObject(Find<CurrencyManager>());
            string[] names = { "광물", "연구표본", "돌연변이" };
            Color[] colors = { new Color(0.45f, 0.88f, 1f), new Color(1f, 0.75f, 0.3f), new Color(0.83f, 0.5f, 1f) };
            for (int i = 0; i < 3; i++)
            {
                float x = i * 170;
                Frame(Rect("Row" + i, panel, x, 0, 166, 58), UIFrameKind.Slot, false);
                panel.Find("Accent" + i).gameObject.SetActive(false);
                Icon("ResourceIcon" + i, panel, i, x + 8, 13, 34);
                TextAt("Name" + i, panel, x + 48, 6, 106, 19, names[i], 12).color = colors[i];
                TextAt("Amount" + i, panel, x + 48, 24, 108, 26, "0", 20).alignment = TextAnchor.MiddleLeft;
                var account = accounts.FindProperty("accounts").GetArrayElementAtIndex(i);
                account.FindPropertyRelative("displayName").stringValue = names[i];
                account.FindPropertyRelative("color").colorValue = colors[i];
            }
            accounts.ApplyModifiedPropertiesWithoutUndo();
            Transform status = Rect("BaseStatus", hud.transform, 0, 0, 250, 142);
            Place((RectTransform)status, Vector2.zero, Vector2.zero, new Vector2(12, 18), new Vector2(250, 142));
            Frame(status, UIFrameKind.Panel, false);
            var baseStatus = status.GetComponent<BaseStatusHUD>() ?? status.gameObject.AddComponent<BaseStatusHUD>();
            Ref(baseStatus, "station", Find<DefenseBase>());
            Ref(baseStatus, "health", TextAt("Health", status, 42, 10, 194, 24, "기지 1,000 / 1,000", 14));
            Icon("BaseIcon", status, 3, 10, 10, 28);
            Ref(baseStatus, "healthFill", Bar("HealthFill", status, 14, 36, 222, new Color(0.2f, 1f, 0.65f)));
            Get<Text>(hud, "collectorStatus").transform.SetParent(status, false);
            TextAt("CollectorStatus", status, 14, 54, 222, 24, "채굴 중  3.0초 / 주기", 13);
            var fill = Get<Image>(hud, "progressFill");
            fill.transform.SetParent(status, false);
            Bar(fill.name, status, 14, 82, 222, new Color(0.2f, 0.9f, 1f));
            Transform oldTrack = panel.Find("ProgressTrack");
            if (oldTrack) oldTrack.gameObject.SetActive(false);
            Get<Text>(hud, "minedTotal").gameObject.SetActive(false);
            var power = Get<Text>(Find<OfflineProgressHUD>(), "power");
            power.transform.SetParent(status, false);
            TextAt(power.name, status, 14, 106, 222, 22, "전투력 0   오프라인 0%", 12);
            Transform powerPanel = Find<OfflineProgressHUD>().transform.Find("PowerPanel");
            if (powerPanel) powerPanel.gameObject.SetActive(false);
        }

        private static void ConfigureStage()
        {
            StageHUD hud = Find<StageHUD>();
            var panel = Rect("StagePanel", hud.transform, 532, 12, 424, 58);
            Frame(panel, UIFrameKind.Panel, false);
            var status = Get<Text>(hud, "status");
            Place(status.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -9), new Vector2(396, 34));
            status.fontSize = 13;
            status.alignment = TextAnchor.UpperLeft;
            Ref(hud, "progress", Bar("StageProgress", panel, 14, 43, 396, new Color(0.2f, 0.85f, 1f)));
            Button next = Get<Button>(hud, "next");
            next.transform.SetParent(hud.transform, false);
            ButtonAt(next.name, hud.transform, 966, 12, 218, 58, "다음 행성 +0 MP", UIFrameKind.Amber);
            if (panel.Find("ResetNotice")) panel.Find("ResetNotice").gameObject.SetActive(false);
        }

        private static void ConfigureArsenal()
        {
            ArsenalHUD hud = Find<ArsenalHUD>();
            Ref(hud, "researchHUD", Find<ResearchHUD>());
            Button toggle = ButtonAt("StorageToggle", hud.transform, 0, 0, 222, 56, "보급 · 보관함  0/24", UIFrameKind.Amber);
            Place((RectTransform)toggle.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-12, 18), new Vector2(222, 56));
            var panel = Rect("InventoryPanel", hud.transform, 0, 0, 552, 544);
            Place(panel, Vector2.one, Vector2.one, new Vector2(-12, -86), new Vector2(552, 544));
            Frame(panel, UIFrameKind.Panel);
            TextAt("Capacity", panel, 20, 12, 468, 32, "보급 · 보관함  0 / 24", 21);
            ButtonAt("Close", panel, 502, 14, 32, 32, "×", UIFrameKind.Slot);
            ButtonAt("RequestSupply", panel, 20, 52, 512, 42, "보급 요청 · 연구표본 5개", UIFrameKind.Amber);
            TextAt("Hint", panel, 20, 493, 512, 22, "같은 종류 · 등급의 미배치 포탑을 드래그하여 합성", 12);
            var viewport = Rect("Viewport", panel, 20, 108, 512, 378);
            viewport.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.07f, 0.3f);
            var slots = Rect("Slots", viewport, 0, 0, 512, 378);
            var grid = slots.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(78, 88);
            grid.spacing = new Vector2(8, 8);
            grid.constraintCount = 6;
            TextAt("Message", panel, 20, 516, 512, 18, "몬스터를 처치하여 연구표본을 획득하세요.", 11);
            var detail = Rect("TurretDetails", hud.transform, 0, 0, 430, 142);
            Place(detail, Vector2.zero, Vector2.zero, new Vector2(278, 18), new Vector2(430, 142));
            Frame(detail, UIFrameKind.Panel);
            TextAt("Stats", detail, 18, 12, 394, 48, "선택한 포탑 정보", 16);
            ButtonAt("Upgrade", detail, 18, 76, 190, 44, "강화 · 광물", UIFrameKind.Amber);
            ButtonAt("Recall", detail, 220, 76, 192, 44, "보관함으로 회수", UIFrameKind.Cyan);
            Frame(hud.transform.Find("TurretTooltip"), UIFrameKind.Panel, false);
            Frame(hud.transform.Find("DragPreview"), UIFrameKind.Cyan, false);
            var build = new SerializedObject(Find<TurretConstructionManager>());
            var plans = build.FindProperty("plans");
            for (int i = 0; i < plans.arraySize; i++)
            {
                var plan = plans.GetArrayElementAtIndex(i);
                plan.FindPropertyRelative("icon").objectReferenceValue = theme.TurretIcon((TurretKind)plan.FindPropertyRelative("kind").intValue);
            }
            build.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureResearch()
        {
            ResearchHUD hud = Find<ResearchHUD>();
            var panel = Rect("ResearchPanel", hud.transform, 0, 0, 600, 500);
            Place(panel, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(600, 500));
            Frame(panel, UIFrameKind.Panel);
            TextAt("Summary", panel, 22, 14, 510, 56, "기지 강화\n광물 0    돌연변이 0", 19);
            ButtonAt("Close", panel, 548, 18, 32, 32, "×", UIFrameKind.Slot);
            Ref(hud, "runTab", ButtonAt("RunTab", panel, 22, 76, 274, 38, "행성 강화", UIFrameKind.Cyan));
            Ref(hud, "mutationTab", ButtonAt("MutationTab", panel, 304, 76, 274, 38, "돌연변이", UIFrameKind.Violet));
            var viewport = Rect("Viewport", panel, 22, 126, 556, 292);
            var content = Rect("Content", viewport, 0, 0, 548, 288);
            Float(hud, "rowSpacing", 96);
            var previews = content.GetComponentsInChildren<ResearchRow>(true);
            for (int i = 0; i < previews.Length; i++)
            {
                var rect = (RectTransform)previews[i].transform;
                rect.anchoredPosition = new Vector2(0, -i * 96);
                previews[i].gameObject.SetActive(i < 3);
            }
            TextAt("Message", panel, 22, 426, 556, 22, "행성 강화 · 행성 이동 시 초기화됩니다.", 12);
            ButtonAt("ManageTurret", panel, 22, 456, 556, 32, "기지 포탑 선택", UIFrameKind.Cyan);
            var toggle = ButtonAt("UpgradeToggle", hud.transform, 0, 0, 180, 56, "기지 강화", UIFrameKind.Cyan);
            Place((RectTransform)toggle.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-246, 18), new Vector2(180, 56));
            Ref(hud, "toggleButton", toggle);
        }

        private static void ConfigureAuxiliary()
        {
            SaveHUD save = Find<SaveHUD>();
            var controls = Rect("SaveControls", save.transform, 0, 0, 270, 130);
            Place(controls, Vector2.one, Vector2.one, new Vector2(-12, -80), new Vector2(270, 130));
            Frame(controls, UIFrameKind.Panel);
            TextAt("SaveStatus", controls, 18, 14, 234, 42, "자동 저장", 12);
            ButtonAt("NewGame", controls, 18, 72, 234, 40, "새 게임 · 전체 초기화", UIFrameKind.Amber);
            var settingsButton = ButtonAt("SettingsToggle", save.transform, 1196, 12, 72, 58, "설정", UIFrameKind.Slot);
            var foldout = save.GetComponent<CUIFoldout>() ?? save.gameObject.AddComponent<CUIFoldout>();
            Ref(foldout, "toggle", settingsButton);
            Ref(foldout, "panel", controls.gameObject);
            controls.gameObject.SetActive(false);
            var confirm = save.transform.Find("ResetConfirmation/Panel");
            Frame(confirm, UIFrameKind.Panel);
            TextAt("Title", confirm, 20, 15, 430, 30, "새 게임을 시작할까요?", 20);
            TextAt("Warning", confirm, 20, 55, 430, 90, "보유 포탑·재화·영구 강화·스테이지를 모두 초기화합니다.\n이 작업은 되돌릴 수 없습니다.\n포탑과 영구 강화를 유지하려면 ‘다음 행성’을 이용하세요.", 14);
            ButtonAt("Confirm", confirm, 245, 162, 205, 34, "모든 진행 초기화", UIFrameKind.Amber);
            ButtonAt("Cancel", confirm, 20, 162, 205, 34, "취소 · 계속 플레이", UIFrameKind.Cyan);
            var offline = Find<OfflineProgressHUD>().transform.Find("OfflineResult/Panel");
            Frame(offline, UIFrameKind.Panel);
            TextAt("Title", offline, 24, 18, 490, 36, "오프라인 탐사 결과", 24);
            ButtonAt("Continue", offline, 24, 354, 492, 36, "계속하기", UIFrameKind.Cyan);
            // Keep the optional debug module usable; no production code references its type.
            var debug = GameObject.Find("DebugResourceCanvas");
            if (debug)
            {
                var root = (RectTransform)debug.transform.Find("DebugRoot");
                Place(root, Vector2.right, Vector2.right, new Vector2(-12, 110), new Vector2(260, 190));
                ButtonAt("Toggle", root, 0, 166, 94, 24, "DEV 자원", UIFrameKind.Slot);
                Frame(root.Find("Panel"), UIFrameKind.Panel);
            }
        }

        private static void ConfigureLabels()
        {
            string[] files = { "Run_AllDamage", "Run_AllFireRate", "Run_MiningSpeed", "Mutation_AdditionalProjectile", "Mutation_ResearchSpecimenReward" };
            string[] names = { "포탑 공격력", "포탑 공격속도", "채굴 속도", "추가 투사체", "연구표본 획득량" };
            string[] descriptions = { "모든 포탑의 피해량 증가", "모든 포탑의 공격속도 증가", "자원 생산 주기 단축", "추가 탄환의 피해 배율 증가", "몬스터 처치 연구표본 획득량 증가" };
            for (int i = 0; i < files.Length; i++)
            {
                var definition = AssetDatabase.LoadAssetAtPath<SpartaPlanet.Research.ResearchDefinition>("Assets/Settings/" + files[i] + ".asset");
                definition.displayName = names[i];
                definition.description = descriptions[i];
                EditorUtility.SetDirty(definition);
            }
            foreach (ResearchRow row in FindAll<ResearchRow>())
            {
                if (!row.Definition) continue;
                row.transform.Find("Title").GetComponent<Text>().text = row.Definition.displayName + "  Lv.0";
                row.transform.Find("Description").GetComponent<Text>().text = row.Definition.description;
                row.transform.Find("Icon").GetComponent<Image>().sprite = theme.UpgradeIcon(row.Definition);
            }
        }
    }
}
