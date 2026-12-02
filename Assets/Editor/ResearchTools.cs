using System;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad] public static class ResearchTools
    {
        public const string Output=StageTools.Output;
        public const string TestKey="SpartaPlanet.Research.Test";
        public const string PhaseKey="SpartaPlanet.Research.Phase";
        static ResearchTools()
        {
            EditorApplication.update+=Poll;
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetInt(PhaseKey,0)>0)ResearchVerification.Begin(SessionState.GetInt(PhaseKey,0));
                if(state==PlayModeStateChange.EnteredEditMode)
                {
                    if(SessionState.GetInt(PhaseKey,0)==2)EditorApplication.delayCall+=()=>EditorApplication.isPlaying=true;
                    else SessionState.SetBool(TestKey,false);
                }
            };
        }
        private static void Poll()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists("Research.request"))return;
            string command=File.ReadAllText("Research.request").Trim();File.Delete("Research.request");
            try{if(command=="setup")Setup();if(command=="verify")Verify();if(command=="refresh")AssetDatabase.Refresh();if(command=="polish")Polish();if(command=="preview"){SessionState.SetBool(TestKey,true);SessionState.SetInt(PhaseKey,2);EditorApplication.isPlaying=true;}}
            catch(Exception e){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/research-error.txt",e.ToString());Debug.LogException(e);}
        }
        internal static void Ref(UnityEngine.Object owner,string property,UnityEngine.Object value)
        {var s=new SerializedObject(owner);s.FindProperty(property).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
        internal static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);
            r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;
        }
        internal static Text Label(string name,Transform parent,float x,float y,float w,float h,string value,int size=14)
        {
            var t=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Text>();t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize=size;t.color=Color.white;t.text=value;t.raycastTarget=false;t.alignment=TextAnchor.MiddleLeft;return t;
        }
        internal static Button Button(string name,Transform parent,float x,float y,float w,float h,string value)
        {
            var r=Rect(name,parent,x,y,w,h);var image=r.gameObject.AddComponent<Image>();image.color=new Color(.12f,.28f,.36f);
            var b=r.gameObject.AddComponent<Button>();b.targetGraphic=image;var text=Label("Label",r,4,0,w-8,h,value,12);text.alignment=TextAnchor.MiddleCenter;return b;
        }
        private static GameObject Canvas(string name,int order)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(go,"Add "+name);go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;go.GetComponent<Canvas>().sortingOrder=order;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;return go;
        }
        private static ResearchDefinition Define(string id,string name,string description,ResearchEffectKind effect,float amount,int threshold=0,int cost=10)
        {
            string path="Assets/Settings/Research_"+id+".asset";
            if(File.Exists(path))throw new InvalidOperationException("Will not overwrite "+path);
            var d=ScriptableObject.CreateInstance<ResearchDefinition>();d.id=id;d.displayName=name;d.description=description;d.maxLevel=threshold>0?1:0;
            d.initialCost=cost;d.costPerLevel=threshold>0?0:5;d.requiredRepeatLevels=threshold;d.effects=new[]{new ResearchEffect{kind=effect,amountPerLevel=amount}};
            AssetDatabase.CreateAsset(d,path);return d;
        }
        [MenuItem("Tools/SpartaPlanet/Set Up Research")]
        public static void Setup()
        {
            if(EditorApplication.isPlaying || UnityEngine.Object.FindAnyObjectByType<PermanentUpgradeManager>())throw new InvalidOperationException("Research already exists or Play Mode active; no overwrite.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var wallet=UnityEngine.Object.FindAnyObjectByType<CurrencyManager>();var build=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();
            var station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();var starter=station?station.GetComponentInChildren<BaseTurret>():null;
            if(!wallet || !build || !starter)throw new InvalidOperationException("Open the configured game scene.");
            Directory.CreateDirectory(Output);EditorSceneManager.SaveScene(scene,Output+"/Before-Research.unity",true);
            var catalog=new[]{
                Define("mining_speed","Efficient extraction","Mining speed +10% per level.",ResearchEffectKind.MiningSpeed,.1f),
                Define("base_range","Long-range targeting","Base turret range +0.5 per level.",ResearchEffectKind.BaseRange,.5f),
                Define("base_fire_rate","Rapid cycling","Base turret attack speed +10% per level.",ResearchEffectKind.BaseFireRate,.1f),
                Define("base_damage","Reinforced rounds","Base turret damage +10% per level.",ResearchEffectKind.BaseDamage,.1f),
                Define("slow_turret","Stasis field","Unlock a buildable turret that slows nearby enemies by 35%.",ResearchEffectKind.UnlockSlowTurret,1,5,50),
                Define("base_explosive","Explosive conversion","Unlock switching the base turret between single and explosive fire.",ResearchEffectKind.BaseExplosive,1,10,100)};
            var go=new GameObject("PermanentUpgradeManager");Undo.RegisterCreatedObjectUndo(go,"Add research manager");var manager=go.AddComponent<PermanentUpgradeManager>();
            Ref(manager,"wallet",wallet);Ref(manager,"construction",build);var ms=new SerializedObject(manager);var array=ms.FindProperty("catalog");array.arraySize=catalog.Length;
            for(int i=0;i<catalog.Length;i++)array.GetArrayElementAtIndex(i).objectReferenceValue=catalog[i];ms.ApplyModifiedPropertiesWithoutUndo();
            CombatEditorTypes.EnsureBulletPrefabs();
            var ts=new SerializedObject(starter);ts.FindProperty("isBaseTurret").boolValue=true;
            ts.FindProperty("explosiveBulletPrefab").objectReferenceValue=CombatEditorTypes.BulletPrefab(TurretKind.Explosive);
            ts.ApplyModifiedPropertiesWithoutUndo();
            foreach(string name in new[]{"Normal","Heavy","Splitter","Fragment"})
            {
                string path=ArsenalSetup.PrefabPath("Monster_"+name);var root=PrefabUtility.LoadPrefabContents(path);
                try{if(!root.GetComponent<CSlowEffect>())root.AddComponent<CSlowEffect>();PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            // Extend the existing plan list without changing existing prefabs or prices.
            string slowPath="Assets/Prefabs/Turret/Turret_Slow.prefab";
            if(File.Exists(slowPath))throw new InvalidOperationException("Slow prefab already exists.");
            var slowRoot=PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(build.Plan(0).prefab));
            BaseTurret slowPrefab;
            try
            {
                slowRoot.name="Turret_Slow";var turret=CombatEditorTypes.ReplaceWithSlow(slowRoot.GetComponent<BaseTurret>());var ss=new SerializedObject(turret);
                ss.FindProperty("isBaseTurret").boolValue=false;ss.ApplyModifiedPropertiesWithoutUndo();
                foreach(var renderer in slowRoot.GetComponentsInChildren<SpriteRenderer>())renderer.color=new Color(.25f,.9f,1);
                var aura=slowRoot.GetComponent<CSlowAura>();var field=new GameObject("StasisField",typeof(SpriteRenderer));field.transform.SetParent(slowRoot.transform,false);
                var sr=field.GetComponent<SpriteRenderer>();sr.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/Circle.png");sr.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/CombatUnlit.mat");
                sr.color=new Color(.15f,.8f,1,.12f);sr.sortingOrder=-2;field.transform.localScale=Vector3.one*6/slowRoot.transform.localScale.x;Ref(aura,"rangeVisual",sr);
                slowPrefab=PrefabUtility.SaveAsPrefabAsset(slowRoot,slowPath).GetComponent<BaseTurret>();
            }
            finally{PrefabUtility.UnloadPrefabContents(slowRoot);}
            var bs=new SerializedObject(build);var plans=bs.FindProperty("plans");int last=plans.arraySize;plans.arraySize++;
            var plan=plans.GetArrayElementAtIndex(last);plan.FindPropertyRelative("kind").enumValueIndex=(int)TurretKind.Slow;plan.FindPropertyRelative("prefab").objectReferenceValue=slowPrefab;
            plan.FindPropertyRelative("currency").enumValueIndex=(int)CurrencyType.Iron;plan.FindPropertyRelative("cost").intValue=60;plan.FindPropertyRelative("requiredResearch").objectReferenceValue=catalog[4];bs.ApplyModifiedPropertiesWithoutUndo();
            var arsenal=UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>();var ars=new SerializedObject(arsenal);var buildPanel=(GameObject)ars.FindProperty("buildPanel").objectReferenceValue;
            var rect=(RectTransform)buildPanel.transform;rect.sizeDelta=new Vector2(rect.sizeDelta.x,162);
            var buttons=ars.FindProperty("buildButtons");buttons.arraySize=last+1;buttons.GetArrayElementAtIndex(last).objectReferenceValue=Button("BuildSlow",rect,10,10+last*36,190,30,"SLOW / RESEARCH LOCKED");ars.ApplyModifiedPropertiesWithoutUndo();
            BuildResearchUI(manager,wallet,build,station,starter,catalog);BuildDebugUI(wallet);
            var notice=UnityEngine.Object.FindAnyObjectByType<StageHUD>().transform.Find("StagePanel/ResetNotice").GetComponent<Text>();notice.text="Resets run progress / Research and RP are kept";
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(Output+"/research-setup.txt","Research definitions, permanent manager, base UI, slow turret and independent debug resource UI connected.");
        }
        private static void BuildResearchUI(PermanentUpgradeManager manager,CurrencyManager wallet,TurretConstructionManager build,DefenseBase station,BaseTurret starter,ResearchDefinition[] catalog)
        {
            var rowRoot=Rect("ResearchRow",null,0,0,512,100);rowRoot.gameObject.AddComponent<Image>().color=new Color(.07f,.13f,.19f);
            var row=rowRoot.gameObject.AddComponent<ResearchRow>();Ref(row,"title",Label("Title",rowRoot,12,6,480,25,"Research",16));
            Ref(row,"description",Label("Description",rowRoot,12,32,480,29,"Effect",12));Ref(row,"status",Label("Status",rowRoot,12,65,336,29,"Cost",11));
            Ref(row,"purchase",Button("Purchase",rowRoot,372,65,128,28,"RESEARCH"));
            var rowAsset=PrefabUtility.SaveAsPrefabAsset(rowRoot.gameObject,"Assets/Prefabs/ResearchRow.prefab").GetComponent<ResearchRow>();UnityEngine.Object.DestroyImmediate(rowRoot.gameObject);
            var canvas=Canvas("ResearchCanvas",40);var hud=canvas.AddComponent<ResearchHUD>();
            Ref(hud,"manager",manager);Ref(hud,"wallet",wallet);Ref(hud,"construction",build);Ref(hud,"station",station);Ref(hud,"baseTurret",starter);Ref(hud,"rowPrefab",rowAsset);
            var panel=Rect("ResearchPanel",canvas.transform,0,0,560,560);panel.anchorMin=panel.anchorMax=panel.pivot=new Vector2(.5f,.5f);panel.anchoredPosition=Vector2.zero;
            panel.anchoredPosition=new Vector2(0,-64);
            panel.gameObject.AddComponent<Image>().color=new Color(.025f,.045f,.075f,1);Ref(hud,"panel",panel.gameObject);
            Ref(hud,"summary",Label("Summary",panel,20,14,475,50,"RESEARCH / Click the base to open",16));Ref(hud,"close",Button("Close",panel,512,14,30,30,"X"));
            var viewport=Rect("Viewport",panel,20,78,520,356);viewport.gameObject.AddComponent<Image>().color=new Color(0,0,0,.15f);viewport.gameObject.AddComponent<RectMask2D>();
            var content=Rect("Content",viewport,0,0,512,catalog.Length*108);Ref(hud,"content",content);
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=28;
            // Real scene preview; runtime rebuilds from the catalog, so added/removed rows follow data.
            for(int i=0;i<catalog.Length;i++)
            {
                var preview=(GameObject)PrefabUtility.InstantiatePrefab(rowAsset.gameObject,content);((RectTransform)preview.transform).anchoredPosition=new Vector2(0,-i*108);
                var pr=preview.GetComponent<ResearchRow>();Ref(pr,"definition",catalog[i]);
                preview.transform.Find("Title").GetComponent<Text>().text=catalog[i].displayName;
                preview.transform.Find("Description").GetComponent<Text>().text=catalog[i].description;
                preview.transform.Find("Status").GetComponent<Text>().text="Cost "+catalog[i].initialCost+" RP / Requires "+catalog[i].requiredRepeatLevels+" levels";
            }
            Ref(hud,"message",Label("Message",panel,20,441,520,28,"Scroll the list. Research is saved automatically.",11));
            Ref(hud,"attackMode",Button("AttackMode",panel,20,478,312,34,"BASE ATTACK: SINGLE / SWITCH"));
            Ref(hud,"manageTurret",Button("ManageTurret",panel,344,478,196,34,"BASE TURRET / WEAPONS"));
            Label("Hint",panel,20,521,520,24,"Scroll for more / Click the base, X, or Esc to close.",12);
            Ref(build,"researchHUD",hud);panel.gameObject.SetActive(false);
        }
        private static void BuildDebugUI(CurrencyManager wallet)
        {
            // Optional module: deleting its script must not break research/editor compilation.
            var debugType=typeof(PermanentUpgradeManager).Assembly.GetType("DebugResourceHUD");if(debugType==null)return;
            var canvas=Canvas("DebugResourceCanvas",60);var hud=canvas.AddComponent(debugType);Ref(hud,"wallet",wallet);
            var root=Rect("DebugRoot",canvas.transform,0,0,260,190);root.anchorMin=root.anchorMax=root.pivot=new Vector2(1,0);root.anchoredPosition=new Vector2(-16,16);
            Ref(hud,"toggle",Button("Toggle",root,0,158,260,32,"TEST RESOURCES [+/-]"));
            var panel=Rect("Panel",root,0,0,260,150);panel.gameObject.AddComponent<Image>().color=new Color(.1f,.055f,.04f,.97f);Ref(hud,"panel",panel.gameObject);
            Ref(hud,"selected",Label("Selected",panel,40,8,180,30,"Iron : 0",13));
            Ref(hud,"previous",Button("Previous",panel,8,8,28,30,"<"));Ref(hud,"next",Button("Next",panel,224,8,28,30,">"));
            Label("AmountLabel",panel,10,48,64,30,"Amount",12);
            var inputRect=Rect("Amount",panel,82,48,168,30);inputRect.gameObject.AddComponent<Image>().color=new Color(.15f,.15f,.15f);
            var input=inputRect.gameObject.AddComponent<InputField>();input.textComponent=Label("Text",inputRect,8,0,152,30,"100",14);input.contentType=InputField.ContentType.IntegerNumber;input.text="100";Ref(hud,"amount",input);
            Ref(hud,"increase",Button("Increase",panel,10,88,115,30,"+ ADD"));Ref(hud,"decrease",Button("Decrease",panel,135,88,115,30,"- REMOVE"));
            Label("Notice",panel,10,121,240,24,"DEV ONLY / Research points are saved",10);panel.gameObject.SetActive(false);
        }
        private static void Polish()
        {
            var hud=UnityEngine.Object.FindAnyObjectByType<ResearchHUD>();if(!hud)return;
            var panel=(RectTransform)hud.transform.Find("ResearchPanel");Undo.RecordObject(panel,"Position research panel");
            panel.anchoredPosition=new Vector2(0,-64);panel.GetComponent<Image>().color=new Color(.025f,.045f,.075f,1);
            panel.Find("Hint").GetComponent<Text>().text="Scroll for more / Click the base, X, or Esc to close.";
            EditorSceneManager.MarkSceneDirty(hud.gameObject.scene);EditorSceneManager.SaveScene(hud.gameObject.scene);
        }
        [MenuItem("Tools/SpartaPlanet/Verify Research")]
        public static void Verify()
        {
            if (ProgressionTools.WarnLegacyVerification()) return;
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            PlayerPrefs.DeleteKey("SpartaPlanet.Research.v1.Verification");
            SessionState.SetBool(TestKey,true);SessionState.SetInt(PhaseKey,1);EditorApplication.isPlaying=true;
        }
    }
}
