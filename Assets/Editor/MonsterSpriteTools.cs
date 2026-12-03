using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    /// <summary>Explicit installation only. Never replaces art when opening or playing a scene.</summary>
    public static class MonsterSpriteTools
    {
        public static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/MonsterSprites"));

        public static void InstallAndVerify()
        {
            try
            {
                Install();
                MonsterSpriteVerification.Begin();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Path.Combine(Output, "installation-error.txt"), error.ToString());
                Debug.LogException(error);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/SpartaPlanet/Install Monster Sprite Art")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play Mode before changing prefab art.");

            InstallMonster("Normal", 200f, 0.12f, 0.84f, 0.16f, 0.7f);
            InstallMonster("Heavy", 150f, 0.18f, 1.16f, 0.20f, 0.82f);
            Directory.CreateDirectory(Output);
            File.WriteAllText(Path.Combine(Output, "installation.txt"),
                "Normal and Heavy: 18 sprites each, shared CSpriteAnimation, original prefab GUIDs and combat settings retained.");
        }

        private static void InstallMonster(string kind, float pixelsPerUnit, float walkSeconds,
            float attackSeconds, float deathSeconds, float barHeight)
        {
            string texturePath = "Assets/Sprites/Monster_" + kind + ".png";
            ImportSheet(texturePath, pixelsPerUnit);
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToArray();
            if (sprites.Length != 18)
                throw new InvalidOperationException(texturePath + " must contain 18 sliced sprites.");

            string prefabPath = "Assets/Prefabs/Enemy/Monster_" + kind + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Transform body = root.transform.Find("Body");
                if (!body || !root.GetComponent<Monster>())
                    throw new InvalidOperationException("Expected existing monster Body in " + prefabPath);

                SpriteRenderer renderer = body.GetComponent<SpriteRenderer>();
                body.localScale = Vector3.one;
                body.localPosition = new Vector3(0f, -0.3f, 0f);
                renderer.color = Color.white;
                renderer.sprite = sprites.Single(sprite => sprite.name == "Move_01");
                renderer.flipX = false;
                renderer.flipY = false;
                foreach (string legacy in new[] { "Outline", "Armor" })
                {
                    Transform shape = root.transform.Find(legacy);
                    if (shape)
                        shape.gameObject.SetActive(false);
                }

                Transform healthBar = root.transform.Find("HealthBar");
                if (healthBar)
                {
                    Vector3 position = healthBar.localPosition;
                    position.y = barHeight;
                    healthBar.localPosition = position;
                }

                SpriteAnimatorTools.Configure(root, renderer, "Monster_" + kind,
                    new[] { sprites.Single(sprite => sprite.name == "Move_01") },
                    Frames(sprites, "Move_"), Frames(sprites, "Attack_"), Frames(sprites, "Death_"),
                    walkSeconds, walkSeconds, attackSeconds, deathSeconds, false);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Sprite[] Frames(Sprite[] sprites, string prefix) => sprites
            .Where(sprite => sprite.name.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();

        private static void ImportSheet(string path, float pixelsPerUnit)
        {
            string kind = Path.GetFileNameWithoutExtension(path).Replace("Monster_", "");
            if (MonsterAnimationInstaller.TryRegisterExisting(kind))
            {
                return;
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer)
                throw new FileNotFoundException("Monster sprite sheet is missing", path);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = pixelsPerUnit;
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
            string[] actions = { "Move", "Attack", "Death" };
            for (int row = 0; row < 3; row++)
            {
                for (int column = 0; column < 6; column++)
                {
                    string name = actions[row] + "_" + (column + 1).ToString("00");
                    rectangles.Add(new SpriteRect
                    {
                        name = name,
                        spriteID = previous.TryGetValue(name, out GUID guid) ? guid : GUID.Generate(),
                        rect = new Rect(column * 320, (2 - row) * 320, 320, 320),
                        alignment = SpriteAlignment.Custom,
                        pivot = new Vector2(0.5f, 52f / 320f)
                    });
                }
            }
            provider.SetSpriteRects(rectangles.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rectangles.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }
    }
}
