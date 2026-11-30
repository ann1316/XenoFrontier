using System;
using System.IO;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.World;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class StageTools
    {
        public const string Output="C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/Stages";
        private const string Key="SpartaPlanet.StageVerification";
        static StageTools()
        {
            EditorApplication.update+=Poll;
            EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key,false)){SessionState.SetBool(Key,false);if(SessionState.GetBool(Key+".Pool",false)){SessionState.SetBool(Key+".Pool",false);PoolVerification.Begin();}else if(SessionState.GetBool(Key+".Audit",false)){SessionState.SetBool(Key+".Audit",false);AuditVerification.Begin();}else StageVerification.Begin();}};
        }
        private static void Poll()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists("Stage.request"))return;
            string command=File.ReadAllText("Stage.request").Trim();File.Delete("Stage.request");
            try{if(command=="setup")Setup();if(command=="pool-setup")PoolSetup.Setup();if(command=="pool-verify"){SessionState.SetBool(Key+".Pool",true);Verify();}if(command=="verify")Verify();if(command=="audit"){SessionState.SetBool(Key+".Audit",true);Verify();}}
            catch(Exception e){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/error.txt",e.ToString());Debug.LogException(e);}
        }
        private static void Ref(UnityEngine.Object obj,string field,UnityEngine.Object value)
        {var s=new SerializedObject(obj);s.FindProperty(field).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
        [MenuItem("Tools/SpartaPlanet/Set Up Procedural Stages")]
        public static void Setup()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
            if(UnityEngine.Object.FindAnyObjectByType<StageManager>())throw new InvalidOperationException("StageManager already exists; no overwrite.");
            var scene=SceneManager.GetActiveScene();
            var station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();var build=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();
            var starter=station?station.GetComponentInChildren<BaseTurret>():null;
            var beacon=UnityEngine.Object.FindAnyObjectByType<MonsterBeacon>();var collector=UnityEngine.Object.FindAnyObjectByType<ResourceCollector>();
            var ground=GameObject.Find("Terrain")?.GetComponent<SpriteRenderer>();
            if(!station || !starter || !build || !beacon || !collector || !ground || !ground.sprite)throw new InvalidOperationException("Open configured game scene.");
            Directory.CreateDirectory(Output);EditorSceneManager.SaveScene(scene,Output+"/Before-LiveScene.unity",true);
            foreach(string name in new[]{"Normal","Heavy","Splitter","Fragment"})
            {
                string path=ArsenalSetup.PrefabPath("Monster_"+name);var root=PrefabUtility.LoadPrefabContents(path);
                try{if(!root.GetComponent<CPathFollower>())root.AddComponent<CPathFollower>();PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            var beaconAsset=PrefabUtility.SaveAsPrefabAsset(beacon.gameObject,"Assets/Prefabs/StageBeacon.prefab").GetComponent<MonsterBeacon>();
            // Use a compact beacon footprint that fits the reserved three-cell-wide road.
            var beaconRoot=PrefabUtility.LoadPrefabContents("Assets/Prefabs/StageBeacon.prefab");
            try{beaconRoot.transform.localScale=Vector3.one*1.4f;PrefabUtility.SaveAsPrefabAsset(beaconRoot,"Assets/Prefabs/StageBeacon.prefab");}finally{PrefabUtility.UnloadPrefabContents(beaconRoot);}
            Undo.RecordObject(beacon.gameObject,"Disable original beacon");beacon.gameObject.SetActive(false);
            var rootGO=new GameObject("MapRoot");var rootAsset=PrefabUtility.SaveAsPrefabAsset(rootGO,"Assets/Prefabs/MapRoot.prefab").transform;UnityEngine.Object.DestroyImmediate(rootGO);
            var tileGO=new GameObject("MapTile",typeof(SpriteRenderer));var sr=tileGO.GetComponent<SpriteRenderer>();
            sr.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Square.png");sr.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CombatUnlit.mat");
            var tileAsset=PrefabUtility.SaveAsPrefabAsset(tileGO,"Assets/Prefabs/MapTile.prefab").GetComponent<SpriteRenderer>();UnityEngine.Object.DestroyImmediate(tileGO);
            var environments=new EnvironmentData[3];
            var groundColors=new[]{new Color(.73f,.54f,.3f),new Color(.65f,.83f,.9f),new Color(.19f,.16f,.19f)};
            var roadColors=new[]{new Color(.47f,.32f,.17f),new Color(.3f,.54f,.65f),new Color(.36f,.3f,.3f)};
            var obstacleColors=new[]{new Color(.36f,.24f,.14f),new Color(.82f,.96f,1f),new Color(1f,.26f,.055f)};
            for(int i=0;i<3;i++)
            {
                var data=ScriptableObject.CreateInstance<EnvironmentData>();data.kind=(EnvironmentKind)i;
                data.groundColor=groundColors[i];data.roadColor=roadColors[i];data.obstacleColor=obstacleColors[i];
                data.decorationColor=i==0?new Color(.9f,.72f,.43f):i==1?Color.white:new Color(.55f,.18f,.1f);
                data.obstacleDensity=.10f+i*.025f;data.clusterRadius=i==1?2:3;
                data.obstacleSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/"+(i==0?"Circle":"Square")+".png");
                string path="Assets/Settings/"+data.kind+"Environment.asset";
                if(File.Exists(path))throw new InvalidOperationException("Will not overwrite "+path);
                AssetDatabase.CreateAsset(data,path);environments[i]=data;
            }
            var mapGO=new GameObject("MapManager");Undo.RegisterCreatedObjectUndo(mapGO,"Add map manager");var map=mapGO.AddComponent<MapManager>();
            Ref(map,"terrain",ground);Ref(map,"station",station);Ref(map,"rootPrefab",rootAsset);Ref(map,"tilePrefab",tileAsset);Ref(map,"beaconPrefab",beaconAsset);
            var config=new SerializedObject(map);var array=config.FindProperty("environments");array.arraySize=3;for(int i=0;i<3;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=environments[i];config.ApplyModifiedPropertiesWithoutUndo();
            var stageGO=new GameObject("StageManager");Undo.RegisterCreatedObjectUndo(stageGO,"Add stage manager");var stage=stageGO.AddComponent<StageManager>();
            Ref(stage,"map",map);Ref(stage,"station",station);Ref(stage,"starterTurret",starter);Ref(stage,"construction",build);
            Ref(stage,"wallet",UnityEngine.Object.FindAnyObjectByType<CurrencyManager>());Ref(stage,"inventory",UnityEngine.Object.FindAnyObjectByType<WeaponInventoryManager>());
            Ref(stage,"collector",collector);Ref(stage,"cameraControl",Camera.main.GetComponent<CameraController>());Ref(stage,"arsenalHUD",UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>());
            Ref(build,"map",map);Ref(Camera.main.GetComponent<CameraController>(),"map",map);
            BuildHUD(stage);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(Output+"/setup.txt","Stage and map managers, three environments, prefabs, route components, reset button and scene references installed.");
        }
        private static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        private static Text Text(string name,Transform parent,float x,float y,float w,float h,string content,int size)
        {
            var text=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");text.text=content;text.fontSize=size;text.color=Color.white;text.raycastTarget=false;text.alignment=TextAnchor.MiddleCenter;return text;
        }
        private static void BuildHUD(StageManager stage)
        {
            var canvas=new GameObject("StageCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));Undo.RegisterCreatedObjectUndo(canvas,"Add stage UI");
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;canvas.GetComponent<Canvas>().sortingOrder=26;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
            var panel=Rect("StagePanel",canvas.transform,0,0,400,112);panel.anchorMin=panel.anchorMax=new Vector2(.5f,1);panel.pivot=new Vector2(.5f,1);panel.anchoredPosition=new Vector2(0,-16);
            panel.gameObject.AddComponent<Image>().color=new Color(.035f,.055f,.085f,.94f);
            var status=Text("Status",panel,8,5,384,40,"PREPARING MAP",13);
            var buttonRect=Rect("NextMap",panel,60,49,280,32);var image=buttonRect.gameObject.AddComponent<Image>();image.color=new Color(.57f,.25f,.12f);var button=buttonRect.gameObject.AddComponent<Button>();button.targetGraphic=image;
            Text("Label",buttonRect,0,0,280,32,"RESET / NEXT MAP",15);
            Text("ResetNotice",panel,8,85,384,20,"Resets turrets, weapons, resources and upgrades",11);
            var hud=canvas.AddComponent<StageHUD>();Ref(hud,"stages",stage);Ref(hud,"status",status);Ref(hud,"next",button);
        }
        [MenuItem("Tools/SpartaPlanet/Verify Procedural Stages")]
        public static void Verify(){if(EditorApplication.isPlayingOrWillChangePlaymode)return;SessionState.SetBool(ResearchTools.TestKey,true);SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    }
}
