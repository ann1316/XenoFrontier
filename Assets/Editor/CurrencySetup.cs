using System;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class CurrencySetup
    {
        public const string Output = "C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/Currency";
        private const string TestKey = "SpartaPlanet.CurrencyTest";
        static CurrencySetup()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += state => {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(TestKey, false))
                { SessionState.SetBool(TestKey, false); CurrencyVerification.Begin(); }
            };
        }
        private static void Poll()
        {
            if (!File.Exists("Currency.request") || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string command = File.ReadAllText("Currency.request").Trim();
            File.Delete("Currency.request");
            try { if (command == "setup") Setup(); if (command == "verify") Verify(); }
            catch (Exception e) { Directory.CreateDirectory(Output); File.WriteAllText(Output + "/error.txt", e.ToString()); Debug.LogException(e); }
        }
        [MenuItem("Tools/SpartaPlanet/Set Up Currency and HUD")]
        public static void Setup()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != "Assets/Scenes/SampleScene.unity") throw new InvalidOperationException("Open SampleScene first.");
            if (UnityEngine.Object.FindAnyObjectByType<CurrencyManager>()) throw new InvalidOperationException("Currency setup already exists; no overwrite performed.");
            var station = UnityEngine.Object.FindAnyObjectByType<DefenseBase>();
            if (!station) throw new InvalidOperationException("Base not found.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene, Output + "/Before-LiveScene.unity", true);
            var managerGO = new GameObject("CurrencyManager"); Undo.RegisterCreatedObjectUndo(managerGO, "Add currency manager");
            var wallet = managerGO.AddComponent<CurrencyManager>();
            var collectorGO = new GameObject("ResourceCollector"); Undo.RegisterCreatedObjectUndo(collectorGO, "Add collector");
            collectorGO.transform.position = station.transform.position + new Vector3(-2, -1, 0);
            var collector = collectorGO.AddComponent<ResourceCollector>();
            var cs = new SerializedObject(collector); cs.FindProperty("targetBase").objectReferenceValue = station; cs.ApplyModifiedPropertiesWithoutUndo();
            SetReward(collectorGO.GetComponent<CReward>(), CurrencyType.Iron, 5, wallet);
            var sr = collectorGO.AddComponent<SpriteRenderer>();
            sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
            sr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CombatUnlit.mat");
            sr.color = new Color(.25f,.75f,.85f); sr.sortingOrder = 15; collectorGO.transform.localScale = new Vector3(.6f,.8f,1);

            foreach (string name in new[] { "Normal", "Heavy", "Splitter", "Fragment" })
            {
                string path = MonsterPath(name);
                var root = PrefabUtility.LoadPrefabContents(path);
                try {
                    var reward = root.GetComponent<CReward>() ?? root.AddComponent<CReward>();
                    SetReward(reward, CurrencyType.MutationPoints, name == "Heavy" ? 4 : 1, null);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                } finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            BuildHUD(wallet, collector);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            File.WriteAllText(Output + "/setup.txt", "Scene wallet, one 3-second / 5-Iron collector, five HUD rows, and four monster reward prefabs connected. Live scene backed up before editing.");
        }
        private static void SetReward(CReward reward, CurrencyType type, int amount, CurrencyManager wallet)
        {
            var s = new SerializedObject(reward); s.FindProperty("currency").enumValueIndex = (int)type;
            s.FindProperty("amount").intValue = amount; s.FindProperty("wallet").objectReferenceValue = wallet; s.ApplyModifiedPropertiesWithoutUndo();
        }
        public static string MonsterPath(string kind) => PrefabPath("Monster_" + kind);
        public static string PrefabPath(string name)
        {
            var paths = AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileNameWithoutExtension(p) == name).ToArray();
            if (paths.Length != 1) throw new InvalidOperationException("Expected one prefab named " + name);
            return paths[0];
        }
        private static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0,1);
            rt.anchoredPosition = new Vector2(x,-y); rt.sizeDelta = new Vector2(width,height); return rt;
        }
        private static Image Panel(string name, Transform parent, float x,float y,float w,float h,Color color)
        { var image = Rect(name,parent,x,y,w,h).gameObject.AddComponent<Image>(); image.color=color; image.raycastTarget=false; return image; }
        private static Text Label(string name, Transform parent,float x,float y,float w,float h,string content,int size,Color color)
        {
            var text=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();
            text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.text=content; text.fontSize=size;
            text.color=color; text.alignment=TextAnchor.MiddleLeft; text.raycastTarget=false;
            text.resizeTextForBestFit=true; text.resizeTextMinSize=12; text.resizeTextMaxSize=size;
            return text;
        }
        private static void BuildHUD(CurrencyManager wallet, ResourceCollector collector)
        {
            var go = new GameObject("CurrencyCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            Undo.RegisterCreatedObjectUndo(go,"Add currency HUD");
            var canvas=go.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=20;
            var scaler=go.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720); scaler.matchWidthOrHeight=.5f;
            var panel=Panel("ResourcePanel",go.transform,20,20,280,350,new Color(.035f,.055f,.085f,.96f)).transform;
            Panel("TopLine",panel,0,0,280,3,new Color(.25f,.85f,.9f));
            Label("Title",panel,18,12,244,27,"PLANET RESOURCES",19,Color.white);
            Label("Subtitle",panel,18,39,244,20,"MINING  +  COMBAT",12,new Color(.5f,.65f,.75f));
            var hud=go.AddComponent<CurrencyHUD>(); var data=new SerializedObject(hud);
            data.FindProperty("wallet").objectReferenceValue=wallet; data.FindProperty("collector").objectReferenceValue=collector;
            var rows=data.FindProperty("rows"); rows.arraySize=wallet.AccountCount;
            for(int i=0;i<wallet.AccountCount;i++)
            {
                var account=wallet.GetAccount(i); float y=70+i*42;
                Panel("Row"+i,panel,12,y,256,36,new Color(.08f,.115f,.16f));
                var accent=Panel("Accent"+i,panel,12,y,3,36,account.color);
                var label=Label("Name"+i,panel,24,y,160,36,account.displayName,16,Color.white);
                var amount=Label("Amount"+i,panel,185,y,70,36,"0",19,account.color); amount.alignment=TextAnchor.MiddleRight;
                var row=rows.GetArrayElementAtIndex(i); row.FindPropertyRelative("type").enumValueIndex=(int)account.type;
                row.FindPropertyRelative("label").objectReferenceValue=label; row.FindPropertyRelative("amount").objectReferenceValue=amount;
                row.FindPropertyRelative("accent").objectReferenceValue=accent;
            }
            data.FindProperty("minedTotal").objectReferenceValue=Label("TotalEarned",panel,18,282,244,20,"TOTAL RESOURCES EARNED   0",12,new Color(.65f,.75f,.8f));
            data.FindProperty("collectorStatus").objectReferenceValue=Label("CollectorStatus",panel,18,305,244,20,"EXTRACTOR  /  3.0s CYCLE",12,new Color(.4f,.9f,.9f));
            Panel("ProgressTrack",panel,18,331,244,4,new Color(.15f,.22f,.28f));
            var progress=Panel("ProgressFill",panel,18,331,244,4,new Color(.25f,.85f,.9f));
            progress.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");
            progress.type=Image.Type.Filled; progress.fillMethod=Image.FillMethod.Horizontal; progress.fillAmount=0;
            data.FindProperty("progressFill").objectReferenceValue=progress;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        [MenuItem("Tools/SpartaPlanet/Verify Currency and HUD")]
        public static void Verify()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            SessionState.SetBool(TestKey,true); EditorApplication.isPlaying=true;
        }
    }
}
