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
    /// <summary>Explicit sprite registration; never animates root or Body transforms.</summary>
    [InitializeOnLoad]
    public static class MonsterAnimationInstaller
    {
        static MonsterAnimationInstaller()
        {
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            const string request = "MonsterRegistration.request";
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request))
            {
                return;
            }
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
                if (command == "apply")
                {
                    Apply();
                }
                if (command == "verify")
                {
                    PreserveSceneEdits();
                    MonsterSpriteVerification.Begin();
                }
            }
            catch (Exception error)
            {
                Directory.CreateDirectory("Logs/MonsterRegistration");
                File.WriteAllText("Logs/MonsterRegistration/error.txt", error.ToString());
                Debug.LogException(error);
            }
        }

        private static void PreserveSceneEdits()
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isDirty)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(scene.path))
                {
                    throw new InvalidOperationException("Save the unnamed scene before verification.");
                }
                Directory.CreateDirectory("Logs/MonsterRegistration");
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene,
                    "Logs/MonsterRegistration/Before-Verification-" + i + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            }
        }

        [Serializable] private sealed class Registration { public Sheet[] sheets; }
        [Serializable] private sealed class Sheet
        {
            public string kind;
            public int width;
            public int height;
            public float pixelsPerUnit;
            public Frame[] frames;
        }
        [Serializable] private sealed class Frame
        {
            public string name;
            public FrameRect rectTopLeft;
            public Vector2 pivot;
        }
        [Serializable] private sealed class FrameRect { public float x, y, w, h; }

        [MenuItem("Tools/SpartaPlanet/Apply Registered Monster Animations")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Stop Play Mode before importing monster animations.");
            }
            var registration = JsonUtility.FromJson<Registration>(File.ReadAllText("Assets/Editor/MonsterFrameRegistration.json"));
            string backup = "Logs/MonsterRegistration/Before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            Directory.CreateDirectory(backup);
            foreach (var sheet in registration.sheets)
            {
                Backup("Assets/Sprites/Monster_" + sheet.kind + ".png.meta", backup);
                Backup("Assets/Prefabs/Enemy/Monster_" + sheet.kind + ".prefab", backup);
                foreach (string extension in new[] { ".anim", ".controller" })
                {
                    foreach (string file in Directory.GetFiles("Assets/Settings", "Monster_" + sheet.kind + "*" + extension))
                    {
                        Backup(file, backup);
                    }
                }
            }
            foreach (var sheet in registration.sheets)
            {
                Register(sheet);
                if (sheet.kind == "Fragment" || sheet.kind == "Splitter")
                {
                    ConfigureNewMonster(sheet.kind);
                }
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Logs/MonsterRegistration");
            File.WriteAllText("Logs/MonsterRegistration/installed.txt", "Four monster sheets registered; Fragment and Splitter Animator clips connected.");
            Debug.Log("Four monster sheets registered. Fragment/Splitter Animator assets connected.");
        }

        public static bool TryRegisterExisting(string kind)
        {
            const string path = "Assets/Editor/MonsterFrameRegistration.json";
            if (!File.Exists(path))
            {
                return false;
            }
            var registration = JsonUtility.FromJson<Registration>(File.ReadAllText(path));
            var sheet = registration.sheets.FirstOrDefault(s => s.kind == kind);
            if (sheet == null)
            {
                return false;
            }
            Register(sheet);
            return true;
        }

        private static void Backup(string file, string directory)
        {
            if (File.Exists(file))
            {
                File.Copy(file, Path.Combine(directory, Path.GetFileName(file)), false);
            }
        }

        private static void Register(Sheet sheet)
        {
            string path = "Assets/Sprites/Monster_" + sheet.kind + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer)
            {
                throw new FileNotFoundException(path);
            }
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (width != sheet.width || height != sheet.height)
            {
                throw new InvalidOperationException(path + ": registration dimensions do not match the image.");
            }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = sheet.pixelsPerUnit;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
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
            var previous = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
            var rectangles = new List<SpriteRect>();
            foreach (var frame in sheet.frames)
            {
                var rect = frame.rectTopLeft;
                rectangles.Add(new SpriteRect
                {
                    name = frame.name,
                    spriteID = previous.TryGetValue(frame.name, out GUID id) ? id : GUID.Generate(),
                    rect = new Rect(rect.x, sheet.height - rect.y - rect.h, rect.w, rect.h),
                    alignment = SpriteAlignment.Custom,
                    pivot = frame.pivot
                });
            }
            provider.SetSpriteRects(rectangles.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rectangles.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void ConfigureNewMonster(string kind)
        {
            string prefabPath = "Assets/Prefabs/Enemy/Monster_" + kind + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var body = root.transform.Find("Body");
                var renderer = body ? body.GetComponent<SpriteRenderer>() : null;
                if (!renderer || !root.GetComponent<Monster>())
                {
                    throw new InvalidOperationException("Expected monster Body renderer: " + prefabPath);
                }
                var sprites = AssetDatabase.LoadAllAssetsAtPath("Assets/Sprites/Monster_" + kind + ".png").OfType<Sprite>().ToArray();
                Sprite[] Frames(string action) => sprites.Where(s => s.name.StartsWith(action + "_")).OrderBy(s => s.name, StringComparer.Ordinal).ToArray();
                var move = Frames("Move");
                var attack = Frames("Attack");
                var death = Frames("Death");
                if (move.Length != 6 || attack.Length != 6 || death.Length != 6)
                {
                    throw new InvalidOperationException("Expected 6 move / 6 attack / 6 death sprites.");
                }
                body.localScale = Vector3.one;
                body.localPosition = new Vector3(0f, kind == "Fragment" ? -0.16f : -0.3f, 0f);
                renderer.color = Color.white;
                renderer.sprite = move[0];
                renderer.flipX = false;
                renderer.flipY = false;
                foreach (string name in new[] { "Outline", "Armor", "SplitMark0", "SplitMark1" })
                {
                    var old = root.transform.Find(name);
                    if (old)
                    {
                        old.gameObject.SetActive(false);
                    }
                }
                SpriteAnimatorTools.Configure(root, renderer, "Monster_" + kind, new[] { move[0] },
                    move, attack, death, 0.12f, kind == "Fragment" ? 0.1f : 0.15f,
                    0.78f, 0.15f, false);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
