using System;
using System.IO;
using System.Linq;
using SpartaPlanet.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class TerrainArtTools
    {
        public static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/TerrainArt"));
        private static readonly string[] Biomes = { "Desert", "Glacier", "Magma" };

        static TerrainArtTools()
        {
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            const string request = "TerrainArt.request";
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
                    Install();
                }
                if (command == "verify")
                {
                    TerrainArtVerification.Begin();
                }
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Path.Combine(Output, "error.txt"), error.ToString());
                Debug.LogException(error);
            }
        }

        public static void RunBatch()
        {
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
                Install();
                TerrainArtVerification.Begin();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Path.Combine(Output, "error.txt"), error.ToString());
                Debug.LogException(error);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        [MenuItem("Tools/SpartaPlanet/Install Terrain Artwork")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Stop Play Mode before installing terrain artwork.");
            }
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var maps = UnityEngine.Object.FindObjectsByType<MapManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (scene.path != "Assets/Scenes/SampleScene.unity" || maps.Length == 0)
            {
                throw new InvalidOperationException("Open the configured SampleScene.");
            }
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Path.Combine(Output, "Before-Terrain-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity"), true);
            foreach (string file in Directory.GetFiles("Assets/Sprites", "Terrain_*.png"))
            {
                string path = file.Replace('\\', '/');
                bool surface = path.EndsWith("_Ground.png") || path.EndsWith("_Road.png");
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!importer)
                {
                    throw new InvalidOperationException("Texture importer missing: " + path);
                }
                importer.textureType = surface ? TextureImporterType.Default : TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 444f;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.wrapMode = surface ? TextureWrapMode.Mirror : TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = surface;
                importer.alphaIsTransparency = !surface;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            var shader = Shader.Find("SpartaPlanet/TerrainSurface");
            if (!shader || ShaderUtil.ShaderHasError(shader))
            {
                throw new InvalidOperationException("Terrain shader did not compile.");
            }
            const string materialPath = "Assets/Materials/TerrainSurface.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            foreach (string biome in Biomes)
            {
                var environment = AssetDatabase.LoadAssetAtPath<EnvironmentData>("Assets/Settings/" + biome + "Environment.asset");
                var data = new SerializedObject(environment);
                data.FindProperty("surfaceMaterial").objectReferenceValue = material;
                data.FindProperty("groundTexture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprites/Terrain_" + biome + "_Ground.png");
                data.FindProperty("roadTexture").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Sprites/Terrain_" + biome + "_Road.png");
                SetSprites(data.FindProperty("obstacleSprites"), biome, new[] { "Obstacle_01", "Obstacle_02", "Obstacle_03", "Obstacle_04" });
                SetSprites(data.FindProperty("decorationSprites"), biome, new[] { "Detail_Pebbles", "Detail_Crack", "Detail_01", "Detail_02" });
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(environment);
            }
            foreach (var map in maps)
            {
                if (!map.GetComponent<CMapSurface>())
                {
                    Undo.AddComponent<CMapSurface>(map.gameObject);
                }
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Path.Combine(Output, "installed.txt"), "Three environment assets connected: 6 surface textures, 12 obstacles, 12 decorations. Existing path and building rules retained.");
        }

        private static void SetSprites(SerializedProperty property, string biome, string[] names)
        {
            property.arraySize = names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Terrain_" + biome + "_" + names[i] + ".png");
                if (!sprite)
                {
                    throw new InvalidOperationException("Missing terrain sprite: " + names[i]);
                }
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprite;
            }
        }
    }
}
