using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class StructureSpriteTools
    {
        public static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/StructureSprites"));
        private static readonly string[] Kinds = { "Base", "Basic", "Explosive", "Chain", "Slow" };
        static StructureSpriteTools() => EditorApplication.update += Poll;

        private static void Poll()
        {
            const string request = "StructureArt.request";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request)) return;
            string command;
            try
            {
                command = File.ReadAllText(request).Trim();
                File.Delete(request);
            }
            catch (IOException) { return; }
            try
            {
                if (command == "apply") Install();
                if (command == "verify") StructureSpriteVerification.Begin();
                if (command == "verify-monsters") MonsterSpriteVerification.Begin();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Path.Combine(Output, "error.txt"), error.ToString());
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/SpartaPlanet/Install Structure Sprite Art")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity") throw new InvalidOperationException("Open SampleScene first.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Path.Combine(Output, "Before-Art-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity"), true);
            foreach (string kind in Kinds) ImportSheet(kind);
            foreach (string kind in Kinds.Skip(1))
            {
                string path = "Assets/Prefabs/Turret/Turret_" + kind + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ApplyTurret(root.GetComponent<BaseTurret>());
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            var station = UnityEngine.Object.FindAnyObjectByType<DefenseBase>();
            if (!station) throw new InvalidOperationException("Scene base missing.");
            Undo.RegisterFullObjectHierarchyUndo(station.gameObject, "Apply structure sprites");
            var oldRenderer = station.GetComponent<SpriteRenderer>();
            if (oldRenderer) oldRenderer.enabled = false;
            Configure(station.gameObject, "Base", new Vector3(0, -0.23f, 0), Vector3.one, 14);
            var bar = station.transform.Find("HealthBar");
            if (bar)
            {
                var position = bar.localPosition;
                position.y = Mathf.Max(position.y, 1.05f);
                bar.localPosition = position;
            }
            foreach (var turret in UnityEngine.Object.FindObjectsByType<BaseTurret>(FindObjectsInactive.Include)) ApplyTurret(turret);
            MonsterSpriteTools.Install();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Path.Combine(Output, "installed.txt"), "Five sheets / 40 frames. Base, base turret and four existing turret prefabs connected. Stats, colliders, root transforms and prefab GUIDs retained.");
        }

        private static void ApplyTurret(BaseTurret turret)
        {
            if (!turret) throw new InvalidOperationException("Turret component missing.");
            // Keep aiming anchors and every gameplay component; hide only primitive art renderers.
            foreach (var renderer in turret.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.transform.name == "StasisField" || renderer.transform.name == "StructureVisual") continue;
                renderer.enabled = false;
            }
            Vector3 position = turret.IsBaseTurret ? new Vector3(0.42f, 0.65f, 0) : new Vector3(0, -0.35f, 0);
            Vector3 scale = turret.IsBaseTurret ? Vector3.one * 0.7f : Vector3.one;
            Configure(turret.gameObject, turret.Kind.ToString(), position, scale, turret.IsBaseTurret ? 22 : 18);
        }

        private static void Configure(GameObject root, string kind, Vector3 position, Vector3 scale, int order)
        {
            var visual = root.transform.Find("StructureVisual");
            if (!visual)
            {
                visual = new GameObject("StructureVisual", typeof(SpriteRenderer)).transform;
                visual.SetParent(root.transform, false);
            }
            visual.localPosition = position;
            visual.localRotation = Quaternion.identity;
            visual.localScale = scale;
            var renderer = visual.GetComponent<SpriteRenderer>();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CombatUnlit.mat");
            renderer.color = Color.white;
            renderer.enabled = true;
            renderer.sortingOrder = order;
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Structure_" + kind + ".png").OfType<Sprite>().ToArray();
            renderer.sprite = sprites.Single(sprite => sprite.name == "Idle_01");
            var idle = sprites.Where(sprite => sprite.name.StartsWith("Idle_", StringComparison.Ordinal)).OrderBy(sprite => sprite.name).ToArray();
            var action = sprites.Where(sprite => sprite.name.StartsWith("Action_", StringComparison.Ordinal)).OrderBy(sprite => sprite.name).ToArray();
            if (kind == "Base") action = new[] { action[1], action[2], action[3], action[0] };
            SpriteAnimatorTools.Configure(root, renderer, "Structure_" + kind, idle, Array.Empty<Sprite>(), action, Array.Empty<Sprite>(),
                kind == "Chain" ? 0.13f : 0.22f, 0.1f, 0.4f, 0.1f, true);
            var structure = root.GetComponent<CStructureVisual>() ?? root.AddComponent<CStructureVisual>();
            var visualSettings = new SerializedObject(structure);
            visualSettings.FindProperty("mirrorToTarget").boolValue = kind == "Basic" || kind == "Explosive";
            visualSettings.FindProperty("muzzleOffset").vector2Value = kind == "Basic" ? new Vector2(-0.57f, 0.72f)
                : kind == "Explosive" ? new Vector2(-0.43f, 0.72f) : new Vector2(0, 1.12f);
            visualSettings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ImportSheet(string kind)
        {
            string path = "Assets/Sprites/Structure_" + kind + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new FileNotFoundException(path);
            var png = File.ReadAllBytes(path);
            int width = (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19];
            int height = (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23];
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = (width / 4f) / (kind == "Base" ? 1.4f : 1.8f);
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            textureSettings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(textureSettings);
            importer.SaveAndReimport();
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects().ToDictionary(rect => rect.name, rect => rect.spriteID);
            var rectangles = new List<SpriteRect>();
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            ImageConversion.LoadImage(source, png);
            Color32[] pixels = source.GetPixels32();
            UnityEngine.Object.DestroyImmediate(source);
            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    string name = (row == 0 ? "Idle_" : "Action_") + (column + 1).ToString("00");
                    int x = column * width / 4;
                    int y = height - (row + 1) * height / 2;
                    var rect = new RectInt(x, y, (column + 1) * width / 4 - x, (row + 1) * height / 2 - row * height / 2);
                    // Align the opaque pedestal, not variable lightning/muzzle flash bounds.
                    int left = rect.xMax, right = rect.xMin, bottom = rect.yMax;
                    for (int py = rect.yMin; py < rect.yMin + rect.height * 0.3f; py++)
                    {
                        for (int px = rect.xMin; px < rect.xMax; px++)
                        {
                            if (pixels[py * width + px].a <= 200) continue;
                            left = Mathf.Min(left, px);
                            right = Mathf.Max(right, px);
                            bottom = Mathf.Min(bottom, py);
                        }
                    }
                    var pivot = new Vector2(((left + right + 1) * 0.5f - x) / rect.width, (bottom - y + 25f) / rect.height);
                    rectangles.Add(new SpriteRect
                    {
                        name = name,
                        spriteID = previous.TryGetValue(name, out GUID guid) ? guid : GUID.Generate(),
                        rect = new Rect(rect.x, rect.y, rect.width, rect.height),
                        alignment = SpriteAlignment.Custom,
                        pivot = pivot
                    });
                }
            }
            provider.SetSpriteRects(rectangles.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rectangles.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }
    }
}
