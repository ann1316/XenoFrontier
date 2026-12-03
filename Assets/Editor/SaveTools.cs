using System;
using System.IO;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class SaveTools
    {
        public const string Output="C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/ProgressSave";
        public const string TestKey="SpartaPlanet.Save.Test";
        public const string PhaseKey="SpartaPlanet.Save.Phase";
        static SaveTools()
        {
            EditorApplication.update+=Poll;
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetInt(PhaseKey,0)>0)SaveVerification.Begin();
                if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetInt(PhaseKey,0)>0)
                    EditorApplication.delayCall+=()=>
                    {
                        string path=Path.Combine(Application.persistentDataPath,"SpartaPlanet.Progress.v1.Verification.json");
                        int phase=SessionState.GetInt(PhaseKey,0);
                        if(phase==4 || phase==5)File.WriteAllText(path,"broken primary");
                        if(phase==5)File.WriteAllText(path+".bak","broken backup");
                        SessionState.SetBool(ResearchTools.TestKey,true);SessionState.SetBool(TestKey,true);EditorApplication.isPlaying=true;
                    };
            };
        }
        private static void Poll()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists("Progress.request"))return;
            string command=File.ReadAllText("Progress.request").Trim();File.Delete("Progress.request");
            try{if(command=="setup")Setup();if(command=="verify")Verify();}
            catch(Exception e){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/error.txt",e.ToString());Debug.LogException(e);}
        }
        private static T Find<T>() where T:UnityEngine.Object=>UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Ref(UnityEngine.Object owner,string key,UnityEngine.Object value)=>SupplyTools.Ref(owner,key,value);
        [MenuItem("Tools/SpartaPlanet/Set Up Progress Saving")]
        public static void Setup()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode first.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/SampleScene.unity")throw new InvalidOperationException("Open SampleScene first.");
            if(Find<SaveManager>())throw new InvalidOperationException("Save manager already installed; existing configuration preserved.");
            Directory.CreateDirectory(Output);EditorSceneManager.SaveScene(scene,Output+"/Before-LiveScene.unity",true);
            var manager=new GameObject("SaveManager").AddComponent<SaveManager>();
            Ref(manager,"stages",Find<StageManager>());Ref(manager,"wallet",Find<CurrencyManager>());
            Ref(manager,"research",Find<PermanentUpgradeManager>());Ref(manager,"inventory",Find<TurretInventoryManager>());
            Ref(manager,"construction",Find<TurretConstructionManager>());Ref(manager,"station",Find<DefenseBase>());
            Ref(manager,"starterTurret",Find<DefenseBase>().GetComponentInChildren<BaseTurret>());
            Ref(manager,"collector",Find<ResourceCollector>());Ref(manager,"cameraControl",Find<CameraController>());
            var so=new SerializedObject(manager);var prefabs=so.FindProperty("monsterPrefabs");prefabs.arraySize=4;
            var names=new[]{"Normal","Heavy","Splitter","Fragment"};
            for(int i=0;i<4;i++)prefabs.GetArrayElementAtIndex(i).objectReferenceValue=AssetDatabase.LoadAssetAtPath<Monster>(CombatEditorTypes.PrefabPath("Monster_"+names[i]));
            so.ApplyModifiedPropertiesWithoutUndo();
            var root=new GameObject("SaveCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=90;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
            var hud=root.AddComponent<SaveHUD>();Ref(hud,"manager",manager);
            var controls=ResearchTools.Rect("SaveControls",root.transform,0,0,300,48);
            controls.anchorMin=controls.anchorMax=controls.pivot=new Vector2(.5f,0);controls.anchoredPosition=new Vector2(0,8);
            controls.gameObject.AddComponent<Image>().color=new Color(.02f,.04f,.07f,.95f);
            Ref(hud,"newGameButton",ResearchTools.Button("NewGame",controls,5,4,160,30,"NEW GAME / RESET ALL"));
            Ref(hud,"status",ResearchTools.Label("SaveStatus",controls,173,4,122,38,"AUTOSAVE / 10 SEC",10));
            var overlay=ResearchTools.Rect("ResetConfirmation",root.transform,0,0,0,0);
            overlay.anchorMin=Vector2.zero;overlay.anchorMax=Vector2.one;overlay.offsetMin=overlay.offsetMax=Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color=new Color(0,0,0,.72f);
            var panel=ResearchTools.Rect("Panel",overlay,0,0,470,210);
            panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,.5f);panel.anchoredPosition=Vector2.zero;
            panel.gameObject.AddComponent<Image>().color=new Color(.08f,.09f,.12f);
            ResearchTools.Label("Title",panel,20,15,430,30,"START A NEW GAME?",20);
            ResearchTools.Label("Warning",panel,20,55,430,90,"This clears ALL progress:\nTurrets, deployment, resources, research and stages.\nYou will restart on planet 1. This cannot be undone.\nUse NEXT PLANET to keep turrets and research.",14);
            var confirm=ResearchTools.Button("Confirm",panel,245,162,205,34,"RESET ALL PROGRESS");
            confirm.GetComponent<Image>().color=new Color(.65f,.16f,.14f);
            Ref(hud,"confirmButton",confirm);Ref(hud,"cancelButton",ResearchTools.Button("Cancel",panel,20,162,205,34,"CANCEL / KEEP PLAYING"));
            Ref(hud,"confirmation",overlay.gameObject);overlay.gameObject.SetActive(false);
            var next=Find<StageHUD>().transform.Find("StagePanel/NextMap");
            if(next)next.GetComponentInChildren<Text>().text="NEXT PLANET";
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(Output+"/setup.txt","SaveManager and scene-authored reset confirmation installed. Autosave 10 seconds, pause/focus loss and quit; atomic JSON + backup.");
        }
        [MenuItem("Tools/SpartaPlanet/Verify Progress Save and Reset")]
        public static void Verify()
        {
            if (ProgressionTools.WarnLegacyVerification()) return;
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!Find<SaveManager>())throw new InvalidOperationException("Install SaveManager first.");
            Directory.CreateDirectory(Output);
            string path=Path.Combine(Application.persistentDataPath,"SpartaPlanet.Progress.v1.Verification.json");
            foreach(string suffix in new[]{"",".bak",".tmp",".reset"})if(File.Exists(path+suffix))File.Delete(path+suffix);
            PlayerPrefs.DeleteKey("SpartaPlanet.Turrets.v1.Verification");PlayerPrefs.DeleteKey("SpartaPlanet.Research.v1.Verification");
            PlayerPrefs.SetString("SpartaPlanet.Turrets.v1.Verification","{\"version\":1,\"items\":[{\"id\":\"legacy\",\"kind\":0,\"grade\":2,\"upgradeLevel\":3}]}");
            PlayerPrefs.SetString("SpartaPlanet.Research.v1.Verification","{\"version\":1,\"points\":40,\"earned\":40,\"explosive\":false,\"entries\":[]}");
            SessionState.SetInt(ResearchTools.PhaseKey,0);SessionState.SetBool(ResearchTools.TestKey,true);
            SessionState.SetBool(TestKey,true);SessionState.SetInt(PhaseKey,1);EditorApplication.isPlaying=true;
        }
    }
}
