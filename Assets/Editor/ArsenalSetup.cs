using System;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class ArsenalSetup
    {
        public const string Output="C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/Arsenal";
        private const string Key="SpartaPlanet.ArsenalTest";
        static ArsenalSetup()
        {
            EditorApplication.update+=Poll;
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key,false))
                {SessionState.SetBool(Key,false);ArsenalVerification.Begin();}
            };
        }
        private static void Poll()
        {
            if(!File.Exists("Arsenal.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)return;
            string command=File.ReadAllText("Arsenal.request").Trim();File.Delete("Arsenal.request");
            try{if(command=="setup")Setup();if(command=="verify")Verify();if(command=="repair-pickup")RepairPickup();if(command=="compact-ui")RebuildUI();}
            catch(Exception e){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/error.txt",e.ToString());Debug.LogException(e);}
        }
        public static string PrefabPath(string name)
        {
            var paths=AssetDatabase.FindAssets(name+" t:Prefab",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).Where(x=>Path.GetFileNameWithoutExtension(x)==name).ToArray();
            if(paths.Length!=1)throw new InvalidOperationException("Expected exactly one prefab: "+name);return paths[0];
        }
        private static void Reference(UnityEngine.Object obj,string field,UnityEngine.Object value)
        {var s=new SerializedObject(obj);s.FindProperty(field).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
        private static T Add<T>(GameObject go) where T:Component=>go.GetComponent<T>() ?? go.AddComponent<T>();
        private static void RepairPickup()
        {
            string path=PrefabPath("WeaponPickup");var root=PrefabUtility.LoadPrefabContents(path);
            try{Add<CTransform>(root);var body=Add<Rigidbody2D>(root);body.bodyType=RigidbodyType2D.Kinematic;body.gravityScale=0;PrefabUtility.SaveAsPrefabAsset(root,path);}
            finally{PrefabUtility.UnloadPrefabContents(root);}
            BlockCurrencyUI();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }
        private static void BlockCurrencyUI()
        {
            var currencyHUD=UnityEngine.Object.FindAnyObjectByType<CurrencyHUD>();
            if(!currencyHUD)return;
            Add<GraphicRaycaster>(currencyHUD.gameObject);
            var panel=currencyHUD.transform.Find("ResourcePanel");
            if(panel && panel.TryGetComponent<Image>(out var image))image.raycastTarget=true;
        }
        private static SpriteRenderer Sprite(string name,Transform parent,string sprite,Vector3 position,Vector3 scale,Color color,int order)
        {
            var go=new GameObject(name);if(parent)go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            var sr=go.AddComponent<SpriteRenderer>();sr.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/"+sprite+".png");
            sr.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CombatUnlit.mat");sr.color=color;sr.sortingOrder=order;return sr;
        }
        private static void Footprint(GameObject go,float worldRadius)
        {
            var footprint=Add<CBuildFootprint>(go);var s=new SerializedObject(footprint);
            s.FindProperty("radius").floatValue=worldRadius/Mathf.Max(.001f,Mathf.Abs(go.transform.lossyScale.x),Mathf.Abs(go.transform.lossyScale.y));s.ApplyModifiedPropertiesWithoutUndo();
        }
        [MenuItem("Tools/SpartaPlanet/Set Up Turrets and Weapons")]
        public static void Setup()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!="Assets/Scenes/SampleScene.unity")throw new InvalidOperationException("Open SampleScene.");
            if(UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>())throw new InvalidOperationException("Arsenal already installed; nothing overwritten.");
            var station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();var wallet=UnityEngine.Object.FindAnyObjectByType<CurrencyManager>();
            var baseTurret=UnityEngine.Object.FindAnyObjectByType<BaseTurret>();var terrain=GameObject.Find("Terrain")?.GetComponent<SpriteRenderer>();
            if(!station || !wallet || !baseTurret || !terrain)throw new InvalidOperationException("Base, wallet, turret and Terrain are required.");
            Directory.CreateDirectory(Output);EditorSceneManager.SaveScene(scene,Output+"/Before-LiveScene.unity",true);
            var inventoryGO=new GameObject("WeaponInventoryManager");Undo.RegisterCreatedObjectUndo(inventoryGO,"Add inventory");var inventory=inventoryGO.AddComponent<WeaponInventoryManager>();
            Add<CWeaponSlot>(baseTurret.gameObject);
            Footprint(station.gameObject,Mathf.Max(.8f,station.GetComponent<SpriteRenderer>()?.bounds.extents.x ?? .8f));
            foreach(var collector in UnityEngine.Object.FindObjectsByType<ResourceCollector>())Footprint(collector.gameObject,.6f);
            foreach(var beacon in UnityEngine.Object.FindObjectsByType<MonsterBeacon>())Footprint(beacon.gameObject,1f);
            var pickupIcon=Sprite("WeaponPickup",null,"Square",Vector3.zero,Vector3.one*.25f,Color.green,60);
            var pickup=pickupIcon.gameObject.AddComponent<WeaponPickup>();Reference(pickup,"icon",pickupIcon);
            var pickupBody=pickup.GetComponent<Rigidbody2D>();pickupBody.bodyType=RigidbodyType2D.Kinematic;pickupBody.gravityScale=0;
            var pickupAsset=PrefabUtility.SaveAsPrefabAsset(pickup.gameObject,"Assets/Prefabs/WeaponPickup.prefab").GetComponent<WeaponPickup>();UnityEngine.Object.DestroyImmediate(pickup.gameObject);
            foreach(string kind in new[]{"Normal","Heavy","Splitter","Fragment"})
            {
                string path=PrefabPath("Monster_"+kind);var root=PrefabUtility.LoadPrefabContents(path);
                try{
                    Add<CDamageOverTime>(root);var drop=Add<CWeaponDrop>(root);var s=new SerializedObject(drop);
                    s.FindProperty("pickupPrefab").objectReferenceValue=pickupAsset;
                    s.FindProperty("chance").floatValue=kind=="Heavy"?.45f:kind=="Fragment"?.1f:.25f;s.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            CombatEditorTypes.EnsureBulletPrefabs();
            var prefabs=new BaseTurret[3];
            for(int i=0;i<3;i++)
            {
                var kind=(TurretKind)i;var go=new GameObject("Turret_"+kind);
                Color color=i==0?new Color(.2f,.8f,1):i==1?new Color(1,.5f,.15f):new Color(.75f,.4f,1);
                Sprite("Foundation",go.transform,"Circle",Vector3.zero,Vector3.one*1.1f,new Color(.12f,.18f,.25f),16);
                Sprite("Core",go.transform,i==1?"Square":"Circle",Vector3.zero,Vector3.one*.6f,color,20);
                var head=new GameObject("Head").transform;head.SetParent(go.transform,false);
                Sprite("Barrel",head,"Square",new Vector3(0,.35f,0),new Vector3(i==1?.26f:.14f,.65f,1),color,21);
                if(i==2)Sprite("Relay",head,"Circle",new Vector3(0,.65f,0),Vector3.one*.25f,Color.white,22);
                var muzzle=new GameObject("Muzzle").transform;muzzle.SetParent(head,false);muzzle.localPosition=new Vector3(0,.7f,0);
                var turret=CombatEditorTypes.AddTurret(go, kind);Footprint(go,.6f);
                var s=new SerializedObject(turret);s.FindProperty("head").objectReferenceValue=head;
                s.FindProperty("muzzle").objectReferenceValue=muzzle;s.FindProperty("bulletPrefab").objectReferenceValue=CombatEditorTypes.BulletPrefab(kind);
                if(turret is BasicTurret)s.FindProperty("explosiveBulletPrefab").objectReferenceValue=CombatEditorTypes.BulletPrefab(TurretKind.Explosive);
                s.FindProperty("fireInterval").floatValue=i==0?.5f:i==1?1.2f:1f;
                s.FindProperty("baseDamage").intValue=i==1?15:10;s.ApplyModifiedPropertiesWithoutUndo();
                prefabs[i]=PrefabUtility.SaveAsPrefabAsset(go,"Assets/Prefabs/Turret/Turret_"+kind+".prefab").GetComponent<BaseTurret>();UnityEngine.Object.DestroyImmediate(go);
            }
            var managerGO=new GameObject("TurretConstructionManager");Undo.RegisterCreatedObjectUndo(managerGO,"Add construction");var construction=managerGO.AddComponent<TurretConstructionManager>();
            var preview=Sprite("BuildPreview",managerGO.transform,"Circle",Vector3.zero,Vector3.one*1.2f,new Color(.2f,1,.3f,.4f),13);preview.enabled=false;
            var selection=Sprite("SelectedTurret",managerGO.transform,"Circle",Vector3.zero,Vector3.one*1.35f,new Color(1,1,.3f,.5f),14);selection.enabled=false;
            var config=new SerializedObject(construction);
            config.FindProperty("wallet").objectReferenceValue=wallet;config.FindProperty("station").objectReferenceValue=station;config.FindProperty("terrain").objectReferenceValue=terrain;
            config.FindProperty("preview").objectReferenceValue=preview;config.FindProperty("selection").objectReferenceValue=selection;config.FindProperty("worldCamera").objectReferenceValue=Camera.main;
            var plans=config.FindProperty("plans");plans.arraySize=3;
            for(int i=0;i<3;i++){var p=plans.GetArrayElementAtIndex(i);p.FindPropertyRelative("kind").enumValueIndex=i;p.FindPropertyRelative("prefab").objectReferenceValue=prefabs[i];p.FindPropertyRelative("currency").enumValueIndex=0;p.FindPropertyRelative("cost").intValue=i==0?20:i==1?35:40;}
            config.ApplyModifiedPropertiesWithoutUndo();
            var events=UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if(!events){var go=new GameObject("EventSystem",typeof(EventSystem));Undo.RegisterCreatedObjectUndo(go,"Add UI input");events=go.GetComponent<EventSystem>();}
            Add<InputSystemUIInputModule>(events.gameObject).AssignDefaultActions();
            BlockCurrencyUI();
            BuildUI(construction,inventory,wallet);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(Output+"/setup.txt","Three unlocked turret prefabs; build footprints and preview; 3-slot equipment; weapon drops; manual merge UI connected.");
        }
        private static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(w,h);return rect;
        }
        private static Text Label(string name,Transform parent,float x,float y,float w,float h,string text,int size=14)
        {
            var label=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize=size;label.text=text;label.color=Color.white;label.alignment=TextAnchor.MiddleLeft;label.raycastTarget=false;
            label.resizeTextForBestFit=true;label.resizeTextMinSize=10;label.resizeTextMaxSize=size;return label;
        }
        private static Button Button(string name,Transform parent,float x,float y,float w,float h,string text)
        {
            var rect=Rect(name,parent,x,y,w,h);var bg=rect.gameObject.AddComponent<Image>();bg.color=new Color(.13f,.21f,.3f);
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=bg;
            var colors=button.colors;colors.highlightedColor=new Color(.6f,.9f,1);colors.disabledColor=new Color(.4f,.4f,.4f,.6f);button.colors=colors;
            Label("Label",rect,8,0,w-16,h,text);return button;
        }
        [MenuItem("Tools/SpartaPlanet/Rebuild Compact Arsenal UI")]
        public static void RebuildUI()
        {
            if(UnityEngine.Object.FindAnyObjectByType<TurretInventoryManager>())
                throw new InvalidOperationException("Supply storage is installed. Edit ArsenalCanvas and TurretInventorySlot; the legacy weapon UI was not restored.");
            var scene=SceneManager.GetActiveScene();
            var old=UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>();
            var build=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();
            var inventory=UnityEngine.Object.FindAnyObjectByType<WeaponInventoryManager>();
            var wallet=UnityEngine.Object.FindAnyObjectByType<CurrencyManager>();
            if(!old || !build || !inventory || !wallet)throw new InvalidOperationException("Open configured game scene.");
            Directory.CreateDirectory(Output);
            EditorSceneManager.SaveScene(scene,Output+"/Before-CompactUI.unity",true);
            Undo.DestroyObjectImmediate(old.gameObject);
            BuildUI(build,inventory,wallet);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Output+"/compact-setup.txt","Compact build toggle and selected turret panel connected.");
        }
        private static void BuildUI(TurretConstructionManager construction,WeaponInventoryManager inventory,CurrencyManager wallet)
        {
            var go=new GameObject("ArsenalCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));Undo.RegisterCreatedObjectUndo(go,"Add arsenal UI");
            go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;go.GetComponent<Canvas>().sortingOrder=25;
            var scale=go.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1280,720);scale.matchWidthOrHeight=.5f;
            var hud=go.AddComponent<ArsenalHUD>();var s=new SerializedObject(hud);
            s.FindProperty("construction").objectReferenceValue=construction;s.FindProperty("inventory").objectReferenceValue=inventory;s.FindProperty("wallet").objectReferenceValue=wallet;
            var toggle=Button("BuildToggle",go.transform,0,0,160,40,"BUILD  [+]");
            var tr=(RectTransform)toggle.transform;tr.anchorMin=tr.anchorMax=tr.pivot=new Vector2(1,1);tr.anchoredPosition=new Vector2(-16,-16);
            s.FindProperty("buildToggle").objectReferenceValue=toggle;
            var build=Rect("BuildPanel",go.transform,0,0,210,126);build.anchorMin=build.anchorMax=build.pivot=new Vector2(1,1);build.anchoredPosition=new Vector2(-16,-62);
            build.gameObject.AddComponent<Image>().color=new Color(.035f,.055f,.085f,.97f);
            s.FindProperty("buildPanel").objectReferenceValue=build.gameObject;
            var buttons=s.FindProperty("buildButtons");buttons.arraySize=3;
            for(int i=0;i<3;i++)buttons.GetArrayElementAtIndex(i).objectReferenceValue=Button("Build"+i,build,10,10+i*36,190,30,((TurretKind)i)+" turret");
            var panel=Rect("ArsenalPanel",go.transform,0,0,320,440);panel.anchorMin=panel.anchorMax=new Vector2(.5f,.5f);panel.pivot=new Vector2(0,1);panel.anchoredPosition=new Vector2(120,220);
            panel.gameObject.AddComponent<Image>().color=new Color(.035f,.055f,.085f,.97f);s.FindProperty("detailPanel").objectReferenceValue=panel;
            s.FindProperty("turretLabel").objectReferenceValue=Label("SelectedTurret",panel,12,8,256,25,"SELECTED TURRET",16);
            s.FindProperty("closeButton").objectReferenceValue=Button("Close",panel,278,8,30,26,"X");
            s.FindProperty("statsLabel").objectReferenceValue=Label("Stats",panel,12,38,296,38,"LEVEL 1 / DAMAGE 10",14);
            s.FindProperty("upgradeButton").objectReferenceValue=Button("Upgrade",panel,12,80,296,32,"UPGRADE");
            Label("SlotsTitle",panel,12,118,296,20,"WEAPON SLOTS / SELECT A SLOT",12);
            buttons=s.FindProperty("slotButtons");buttons.arraySize=3;
            for(int i=0;i<3;i++){
                var slot=Button("Slot"+i,panel,12+i*100,142,96,52,(i+1)+"  Empty");
                var outline=slot.gameObject.AddComponent<Outline>();outline.effectColor=Color.cyan;outline.effectDistance=new Vector2(2,-2);
                slot.GetComponentInChildren<Text>().alignment=TextAnchor.MiddleCenter;
                buttons.GetArrayElementAtIndex(i).objectReferenceValue=slot;
            }
            s.FindProperty("previousGrade").objectReferenceValue=Button("PreviousGrade",panel,12,202,32,26,"<");
            s.FindProperty("gradeLabel").objectReferenceValue=Label("Grade",panel,54,202,210,26,"INVENTORY / GRADE 1");
            s.FindProperty("nextGrade").objectReferenceValue=Button("NextGrade",panel,276,202,32,26,">");
            buttons=s.FindProperty("weaponButtons");buttons.arraySize=3;
            for(int i=0;i<3;i++)buttons.GetArrayElementAtIndex(i).objectReferenceValue=Button("Weapon"+i,panel,12,234+i*29,296,25,WeaponInventoryManager.Name((WeaponKind)i)+" x0");
            s.FindProperty("effectLabel").objectReferenceValue=Label("Effect",panel,12,323,296,30,"Select a weapon",11);
            s.FindProperty("equipButton").objectReferenceValue=Button("Equip",panel,12,356,142,28,"EQUIP");
            s.FindProperty("removeButton").objectReferenceValue=Button("Unequip",panel,166,356,142,28,"UNEQUIP");
            s.FindProperty("mergeButton").objectReferenceValue=Button("Merge",panel,12,389,296,27,"MERGE 3 -> 1");
            s.FindProperty("messageLabel").objectReferenceValue=Label("Message",panel,12,418,296,18,"",10);
            s.ApplyModifiedPropertiesWithoutUndo();build.gameObject.SetActive(false);panel.gameObject.SetActive(false);
        }
        [MenuItem("Tools/SpartaPlanet/Verify Turrets and Weapons")]
        public static void Verify(){if(EditorApplication.isPlayingOrWillChangePlaymode)return;SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    }
}
