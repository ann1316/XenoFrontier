using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace SpartaPlanet.Combat.Editor
{
    [InitializeOnLoad]
    public static class DefenseSetup
    {
        public const string Root = "Assets";
        public const string Output = "C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/SpartaDefense";
        private const string Request = "SpartaDefense.request";
        private const string TestKey = "SpartaDefense.Test";
        private static Material material;
        private static Sprite circle, square;
        static DefenseSetup()
        {
            EditorApplication.update += CheckRequest;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(TestKey, false))
                { SessionState.SetBool(TestKey, false); DefenseVerification.Begin(); }
            };
        }
        private static void CheckRequest()
        {
            if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string command = File.ReadAllText(Request).Trim();
            File.Delete(Request);
            try
            {
                if (command == "setup") Build();
                if (command == "movement") UpgradeMonsterMovement();
                if (command == "cloning") UpgradeSharedCloning();
                if (command == "setup" || command == "verify" || command == "movement" || command == "cloning") Verify();
            }
            catch (Exception ex) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/error.txt", ex.ToString()); Debug.LogException(ex); }
        }
        [MenuItem("Tools/SpartaPlanet/Verify Defense Combat")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(TestKey, true);
            EditorApplication.isPlaying = true;
        }
        private static bool NeedsCloning(GameObject go)
            => go.GetComponent<Monster>() || go.GetComponent<MonsterBeacon>() || go.GetComponent<BaseTurret>();

        [MenuItem("Tools/SpartaPlanet/Upgrade Shared Cloning")]
        public static void UpgradeSharedCloning()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("Open the existing saved game scene before upgrading.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-CClone-LiveScene.unity", true);
            int prefabCount = 0, sceneCount = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset || !NeedsCloning(asset)) continue;
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!contents.GetComponent<CClone>()) contents.AddComponent<CClone>();
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    prefabCount++;
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (NeedsCloning(t.gameObject) && !t.GetComponent<CClone>())
                    { Undo.AddComponent<CClone>(t.gameObject); sceneCount++; }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText(Output + "/cloning-migration.txt", "CClone attached: " + prefabCount + " prefabs, " + sceneCount + " scene objects.");
        }
        private static void ConfigureMonsterBody(GameObject go)
        {
            if (!go.GetComponent<CTransform>()) go.AddComponent<CTransform>();
            var rb = go.GetComponent<Rigidbody2D>();
            if (!rb) rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation2D.None;
        }
        [MenuItem("Tools/SpartaPlanet/Upgrade Monster CTransform Movement")]
        public static void UpgradeMonsterMovement()
        {
            int count = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset || !asset.GetComponent<Monster>()) continue;
                var contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    ConfigureMonsterBody(contents);
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    count++;
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/movement-migration.txt", "CTransform + kinematic Rigidbody2D configured on " + count + " monster prefabs.");
        }
        private static void Set(UnityEngine.Object obj, string field, UnityEngine.Object value)
        { var s = new SerializedObject(obj); s.FindProperty(field).objectReferenceValue = value; s.ApplyModifiedPropertiesWithoutUndo(); }
        private static Sprite MakeSprite(string name, bool round)
        {
            string path = Root + "/Sprites/" + name + ".png";
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                tex.SetPixel(x, y, new Color(1, 1, 1, round ? Mathf.Clamp01(31 - Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(32, 32))) : 1));
            tex.Apply(); File.WriteAllBytes(path, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single; importer.spritePixelsPerUnit = 64; importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        private static GameObject Visual(string name, Transform parent, Sprite sprite, Vector3 position, Vector3 scale, Color color, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.color = color; sr.sharedMaterial = material; sr.sortingOrder = order;
            return go;
        }
        private static Transform Bar(Transform parent, float y, float width, Color color)
        {
            var root = new GameObject("HealthBar").transform; root.SetParent(parent, false); root.localPosition = new Vector3(0, y, 0); root.localScale = new Vector3(width, .09f, 1);
            Visual("Background", root, square, Vector3.zero, Vector3.one, new Color(.12f,.15f,.18f), 39);
            return Visual("Fill", root, square, Vector3.zero, Vector3.one, color, 40).transform;
        }
        private static Monster MakeMonster(string name, MonsterKind kind, int hp, float speed, float size, Color color, bool fragment, Monster fragmentPrefab)
        {
            var go = new GameObject(name);
            Visual("Outline", go.transform, circle, Vector3.zero, Vector3.one * (size+.08f), Color.white, 19);
            Visual("Body", go.transform, circle, Vector3.zero, Vector3.one*size, color, 20);
            if (kind == MonsterKind.Heavy) Visual("Armor", go.transform, square, Vector3.zero, new Vector3(.35f,.35f,1), new Color(.65f,.75f,.85f), 21);
            if (kind == MonsterKind.Splitter && !fragment)
                for (int i = 0; i < 2; i++) Visual("SplitMark" + i, go.transform, circle, new Vector3(i == 0 ? -.15f : .15f,0,0), Vector3.one*.17f, new Color(.95f,.65f,1), 21);
            ConfigureMonsterBody(go);
            var monster = SpartaPlanet.Editor.CombatEditorTypes.AddMonster(go, kind, fragment); var so = new SerializedObject(monster);
            so.FindProperty("kind").enumValueIndex = (int)kind; so.FindProperty("maxHP").intValue = hp; so.FindProperty("moveSpeed").floatValue = speed; so.FindProperty("isFragment").boolValue = fragment;
            if (monster is SplitterMonster) so.FindProperty("fragmentPrefab").objectReferenceValue = fragmentPrefab;
            so.FindProperty("healthFill").objectReferenceValue = Bar(go.transform,size/2+.2f,size,new Color(.3f,.95f,.4f));
            so.ApplyModifiedPropertiesWithoutUndo();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go,Root+"/Prefabs/"+name+".prefab"); UnityEngine.Object.DestroyImmediate(go);
            return prefab.GetComponent<Monster>();
        }
        [MenuItem("Tools/SpartaPlanet/Set Up Defense Combat")]
        public static void Build()
        {
            Directory.CreateDirectory(Output);
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity") throw new InvalidOperationException("Open SampleScene before applying the defense setup.");
            // Preserve the live scene, including user edits that may not yet exist on disk.
            EditorSceneManager.SaveScene(scene, Output + "/Before-LiveScene.unity", true);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var station = all.Single(t => t.name == "Base");
            if (station.GetComponent<DefenseBase>()) throw new InvalidOperationException("Defense setup already exists; no overwrite performed.");
            var enemy = all.Single(t => t.name == "Enemy");
            foreach (string folder in new[]{"Sprites","Materials","Prefabs"}) Directory.CreateDirectory(Root+"/"+folder);
            AssetDatabase.Refresh();
            circle = MakeSprite("Circle",true); square = MakeSprite("Square",false);
            material = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default")); AssetDatabase.CreateAsset(material,Root+"/Materials/CombatUnlit.mat");
            var fragment = MakeMonster("Monster_Fragment",MonsterKind.Splitter,15,2f,.32f,new Color(.72f,.35f,.9f),true,null);
            var normal = MakeMonster("Monster_Normal",MonsterKind.Normal,30,1.5f,.55f,Color.black,false,null);
            var heavy = MakeMonster("Monster_Heavy",MonsterKind.Heavy,100,.65f,1f,new Color(.16f,.22f,.3f),false,null);
            var splitter = MakeMonster("Monster_Splitter",MonsterKind.Splitter,40,1.2f,.7f,new Color(.48f,.12f,.65f),false,fragment);
            var bulletGO = Visual("TurretBullet",null,circle,Vector3.zero,Vector3.one*.18f,new Color(1,.85f,.16f),50);
            bulletGO.AddComponent<SingleTargetBullet>(); var bulletPrefab = PrefabUtility.SaveAsPrefabAsset(bulletGO,Root+"/Prefabs/TurretBullet.prefab"); UnityEngine.Object.DestroyImmediate(bulletGO);
            var baseController = Undo.AddComponent<DefenseBase>(station.gameObject);
            var baseBar = Bar(station, .72f, .65f, new Color(.1f,.85f,.9f)); Set(baseController,"healthFill",baseBar);
            var rb = station.GetComponent<Rigidbody2D>(); if(rb) { Undo.RecordObject(rb,"Keep Base fixed");rb.gravityScale=0; }
            var turret = new GameObject("BaseTurret"); turret.transform.SetParent(station,false);
            var scale = station.lossyScale; turret.transform.localScale = new Vector3(1/scale.x,1/scale.y,1);
            Visual("Mount",turret.transform,circle,Vector3.zero,Vector3.one*.65f,new Color(.08f,.3f,.36f),29);
            var head = new GameObject("Head").transform;head.SetParent(turret.transform,false);
            Visual("Barrel",head,square,new Vector3(0,.35f,0),new Vector3(.19f,.7f,1),new Color(.1f,.7f,.8f),30);
            Visual("Pivot",head,circle,Vector3.zero,Vector3.one*.38f,new Color(.1f,.7f,.8f),31);
            var muzzle = new GameObject("Muzzle").transform; muzzle.SetParent(head,false);muzzle.localPosition=new Vector3(0,.75f,0);
            var gun = turret.AddComponent<BasicTurret>();Set(gun,"defendedBase",baseController);Set(gun,"head",head);Set(gun,"muzzle",muzzle);Set(gun,"bulletPrefab",bulletPrefab.GetComponent<TurretBullet>());
            var oldMovement=enemy.GetComponent<global::Enemy>();if(oldMovement) {Undo.RecordObject(oldMovement,"Beacon is stationary");oldMovement.enabled=false;}
            Undo.RecordObject(enemy.gameObject,"Enemy becomes beacon");enemy.name="MonsterBeacon";
            var beaconBody=enemy.GetComponent<Rigidbody2D>();if(beaconBody){Undo.RecordObject(beaconBody,"Beacon is stationary");beaconBody.bodyType=RigidbodyType2D.Static;}
            var beaconRenderer=enemy.GetComponent<SpriteRenderer>();if(beaconRenderer){Undo.RecordObject(beaconRenderer,"Beacon tint");beaconRenderer.color=new Color(1,.55f,.15f);beaconRenderer.sortingOrder=5;}
            var beacon=Undo.AddComponent<MonsterBeacon>(enemy.gameObject);Set(beacon,"targetBase",baseController);
            var bs=new SerializedObject(beacon);var prefabs=bs.FindProperty("monsterPrefabs");prefabs.arraySize=3;
            prefabs.GetArrayElementAtIndex(0).objectReferenceValue=normal;prefabs.GetArrayElementAtIndex(1).objectReferenceValue=heavy;prefabs.GetArrayElementAtIndex(2).objectReferenceValue=splitter;bs.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(Output+"/setup.txt","SUCCESS: existing SampleScene updated; Enemy -> MonsterBeacon; 3 monster types + non-recursive fragments; Base turret and targeted bullets.\n");
        }
    }
}

