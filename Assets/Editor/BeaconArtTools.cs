using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SpartaPlanet.Combat;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    /// <summary>Imports the burrow artwork without changing beacon spawning or map rules.</summary>
    [InitializeOnLoad]
    public static class BeaconArtTools
    {
        private const string ImagePath = "Assets/Sprites/Beacon_Burrow.png";
        private const string PrefabPath = "Assets/Prefabs/StageBeacon.prefab";
        private const string RequestPath = "BeaconArt.request";

        static BeaconArtTools()
        {
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode
                || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(RequestPath))
                return;

            string command = File.ReadAllText(RequestPath).Trim();
            File.Delete(RequestPath);
            try
            {
                if (command == "animate")
                    ApplyAnimation();
                else
                    Apply();
            }
            catch (Exception exception)
            {
                Directory.CreateDirectory("Logs/BeaconArt");
                File.WriteAllText("Logs/BeaconArt/error.txt", exception.ToString());
                Debug.LogException(exception);
            }
        }

        [MenuItem("Tools/SpartaPlanet/Apply Burrow Beacon Artwork")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before changing the beacon prefab.");

            AssetDatabase.ImportAsset(ImagePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(ImagePath);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            // Keep the original root scale and building footprint. Only the artwork is enlarged.
            importer.spritePixelsPerUnit = width * 1.4f / 2.5f;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(0.5f, 0.35f);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ImagePath);
            if (!sprite)
                throw new InvalidOperationException("Burrow sprite import failed.");

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.color = Color.white;
                if (!root.GetComponent<MonsterBeacon>() || !root.GetComponent<CClone>())
                    throw new InvalidOperationException("Beacon spawning components are missing.");
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var beacon = prefab.GetComponent<MonsterBeacon>();
            if (prefab.GetComponent<SpriteRenderer>().sprite != sprite || beacon.MonsterPrefabs.Count != 3)
                throw new InvalidOperationException("Saved beacon references failed validation.");

            Directory.CreateDirectory("Logs/BeaconArt");
            File.WriteAllText("Logs/BeaconArt/applied.txt",
                "PASS\nSprite: " + ImagePath + "\nSource: " + width + "x" + height
                + "\nPivot: 0.5, 0.35\nCanvas width in world: 2.5\nOriginal root scale, footprint, spawn interval and three monster references retained.");
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }

        [MenuItem("Tools/SpartaPlanet/Apply Burrow Beacon Animation")]
        public static void ApplyAnimation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode first.");
            const string sheetPath = "Assets/Sprites/Beacon_Burrow_Animation.png";
            AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(sheetPath);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = width / 4f * 1.4f / 2.5f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects().ToDictionary(rect => rect.name, rect => rect.spriteID);
            var rectangles = new List<SpriteRect>();
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color32[] pixels;
            try
            {
                ImageConversion.LoadImage(source, File.ReadAllBytes(sheetPath));
                pixels = source.GetPixels32();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(source);
            }
            for (int row = 0; row < 2; row++)
            {
                for (int column = 0; column < 4; column++)
                {
                    int x = column * width / 4;
                    int y = height - (row + 1) * height / 2;
                    int cellWidth = (column + 1) * width / 4 - x;
                    int cellHeight = (row + 1) * height / 2 - row * height / 2;
                    int left = x + cellWidth;
                    int right = x;
                    int bottom = y + cellHeight;
                    // Register the root skirt; changing mouth/crest bounds must not shift the structure.
                    for (int py = y; py < y + cellHeight * 0.3f; py++)
                    {
                        for (int px = x; px < x + cellWidth; px++)
                        {
                            if (pixels[py * width + px].a < 200)
                                continue;
                            left = Mathf.Min(left, px);
                            right = Mathf.Max(right, px);
                            bottom = Mathf.Min(bottom, py);
                        }
                    }
                    if (left > right)
                        throw new InvalidOperationException("No root skirt in animation frame.");
                    string name = (row == 0 ? "Idle_" : "Action_") + (column + 1).ToString("00");
                    rectangles.Add(new SpriteRect
                    {
                        name = name,
                        spriteID = previous.TryGetValue(name, out GUID guid) ? guid : GUID.Generate(),
                        rect = new Rect(x, y, cellWidth, cellHeight),
                        alignment = SpriteAlignment.Custom,
                        pivot = new Vector2(((left + right + 1) * 0.5f - x) / cellWidth,
                            (bottom - y + cellHeight * 0.22f) / cellHeight)
                    });
                }
            }
            provider.SetSpriteRects(rectangles.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rectangles.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToArray();
            var idle = sprites.Where(sprite => sprite.name.StartsWith("Idle_", StringComparison.Ordinal)).OrderBy(sprite => sprite.name).ToArray();
            var action = sprites.Where(sprite => sprite.name.StartsWith("Action_", StringComparison.Ordinal)).OrderBy(sprite => sprite.name).ToArray();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = idle[0];
                renderer.color = Color.white;
                SpriteAnimatorTools.Configure(root, renderer, "Beacon_Burrow",
                    new[] { idle[0], idle[1], idle[2], idle[3], idle[2], idle[1] }, Array.Empty<Sprite>(),
                    new[] { action[0], action[1], action[2], action[3], idle[0] }, Array.Empty<Sprite>(),
                    0.25f, 0.1f, 0.65f, 0.1f, false);
                var visual = root.GetComponent<CStructureVisual>() ?? root.AddComponent<CStructureVisual>();
                var fields = new SerializedObject(visual);
                fields.FindProperty("mirrorToTarget").boolValue = false;
                fields.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs/BeaconArt");
            File.WriteAllText("Logs/BeaconArt/animation-applied.txt", "PASS: 8 aligned sprites, 1.5s idle and 0.65s spawn reaction, shared Animator components connected.");
        }
    }
}
