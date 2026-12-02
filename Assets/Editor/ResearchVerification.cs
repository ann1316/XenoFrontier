using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.Research;
using SpartaPlanet.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    public sealed class ResearchVerification
    {
        private IEnumerator run;private double started;private bool background;private int phase;
        private readonly List<string> checks=new List<string>();
        public static void Begin(int phase)
        {
            var t=new ResearchVerification{phase=phase,started=EditorApplication.timeSinceStartup,background=Application.runInBackground};
            Application.runInBackground=true;t.run=t.Run();EditorApplication.update+=t.Tick;
        }
        private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        private void Tick()
        {
            try{if(!EditorApplication.isPlaying)throw new Exception("Play interrupted");if(EditorApplication.timeSinceStartup-started>100)throw new Exception("Timeout");if(!run.MoveNext())Finish(true,"");}
            catch(Exception e){Finish(false,e.ToString());}
        }
        private IEnumerator Run()
        {
            var stage=UnityEngine.Object.FindAnyObjectByType<StageManager>();while(!stage.Ready)yield return null;
            foreach(var beacon in stage.Map.Beacons)beacon.enabled=false;
            var station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();var turret=station.GetComponentInChildren<BaseTurret>();turret.enabled=false;
            var collector=UnityEngine.Object.FindAnyObjectByType<ResourceCollector>();collector.enabled=false;
            var research=PermanentUpgradeManager.Instance;var wallet=CurrencyManager.Instance;var build=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();
            var hud=UnityEngine.Object.FindAnyObjectByType<ResearchHUD>();
            var debug=UnityEngine.Object.FindObjectsByType<MonoBehaviour>().FirstOrDefault(x=>x && x.GetType().Name=="DebugResourceHUD");
            Check(research && hud,"Scene setup missing");
            if(phase==2)
            {
                Check(research.ExportProgress()==SessionState.GetString("ResearchExpected",""),"Research save did not survive Play Mode restart");
                Check(research.RepeatLevels==10 && research.BaseExplosiveEnabled && build.IsPlanUnlocked(3),"Unlocks/mode not restored");
                Check(hud.TryToggleAt(station.transform.position) && hud.IsOpen,"Base click did not open research");
                if(debug)
                {
                    var debugSettings=new SerializedObject(debug);
                    ((Button)debugSettings.FindProperty("toggle").objectReferenceValue).onClick.Invoke();
                    for(int i=0;i<4;i++)((Button)debugSettings.FindProperty("next").objectReferenceValue).onClick.Invoke();
                }
                Canvas.ForceUpdateCanvases();float renderUntil=Time.time+2;while(Time.time<renderUntil)yield return null;
                ScreenCapture.CaptureScreenshot(ResearchTools.Output+"/ResearchUI.png");
                int f=Time.frameCount;while(Time.frameCount<f+3)yield return null;
                hud.GetComponentInChildren<ScrollRect>().verticalNormalizedPosition=0;
                renderUntil=Time.time+.5f;while(Time.time<renderUntil)yield return null;
                ScreenCapture.CaptureScreenshot(ResearchTools.Output+"/ResearchUniqueUI.png");
                f=Time.frameCount;while(Time.frameCount<f+3)yield return null;
                checks.Add("Fresh Play Mode session restores points, repeat/unique research levels, unlocks and base attack mode.");
                yield break;
            }
            var defs=research.Catalog.ToArray();Check(defs.Length==6 && hud.Rows.Count==6,"Catalog not reflected by UI");
            Check(hud.TryToggleAt(station.transform.position) && hud.IsOpen,"Base click did not open research");
            Check(!build.Selected && !build.IsBuilding,"Research and turret selection conflict");
            hud.TryToggleAt(station.transform.position);Check(!hud.IsOpen,"Repeated base click did not close research");
            Check(!build.IsPlanUnlocked(3),"Slow turret starts unlocked");
            wallet.RestoreMutationPoints(0,0);Check(!research.TryPurchase(defs[0]) && research.Level(defs[0])==0,"Insufficient funds purchase succeeded");
            wallet.TryAdd(CurrencyType.MutationPoints,5000);Check(!research.TryPurchase(defs[4]),"Unique ignored threshold");
            float interval=collector.Interval,range=turret.EffectiveRange,fire=turret.EffectiveInterval;int damage=turret.Damage;
            int expectedPoints=5000;
            int[] counts={3,3,2,2};
            for(int d=0;d<4;d++)for(int i=0;i<counts[d];i++)
            {
                expectedPoints-=defs[d].Cost(research.Level(defs[d]));
                if(d==0 && i==0){hud.Rows[0].PurchaseButton.onClick.Invoke();Check(research.Level(defs[0])==1,"UI purchase was not connected");}
                else Check(research.TryPurchase(defs[d]),"Repeat purchase failed");
            }
            Check(research.RepeatLevels==10 && wallet.GetBalance(CurrencyType.MutationPoints)==expectedPoints,"Levels/cost mismatch");
            Check(Mathf.Abs(collector.Interval-interval/1.3f)<.001f && Mathf.Abs(turret.EffectiveRange-range-1.5f)<.001f && Mathf.Abs(turret.EffectiveInterval-fire/1.2f)<.001f && turret.Damage==Mathf.RoundToInt(damage*1.2f),"Research stats incorrect");
            for(int d=4;d<6;d++){Check(research.TryPurchase(defs[d]),"Unique purchase failed");int balance=wallet.GetBalance(CurrencyType.MutationPoints);Check(!research.TryPurchase(defs[d]) && balance==wallet.GetBalance(CurrencyType.MutationPoints),"Unique was charged twice");}
            research.ToggleBaseAttack();Check(turret.Kind==TurretKind.Explosive,"Base attack mode did not change");
            Check(build.Plan(0).prefab.Kind==TurretKind.Basic && build.Plan(0).prefab.Damage==10,"Research changed ordinary turret prefab");
            checks.Add("Base toggle UI; insufficient funds/threshold guards; repeat costs/stats; unique one-time purchases; base-only effects and explosive mode.");
            // Real shot: the converted base turret damages multiple nearby targets.
            var clone=build.GetComponent<CClone>();var normal=AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_Normal"));
            var a=clone.Create(normal,station.transform.position+Vector3.up*3,Quaternion.identity);var b=clone.Create(normal,a.transform.position+Vector3.right*.5f,Quaternion.identity);
            int ahp=a.CurrentHP,bhp=b.CurrentHP;turret.enabled=true;float deadline=Time.time+2;
            while(Time.time<deadline && (a.CurrentHP==ahp || b.CurrentHP==bhp))yield return null;
            turret.enabled=false;Check(a.CurrentHP<ahp && b.CurrentHP<bhp,"Converted base attack did not splash");CPooledObject.Release(a.gameObject);CPooledObject.Release(b.gameObject);
            wallet.TryAdd(CurrencyType.Iron,5000);BaseTurret slow=null;
            for(int x=2;x<stage.Map.Layout.Width-2 && !slow;x++)for(int y=2;y<stage.Map.Layout.Height-2 && !slow;y++)
            {var pos=stage.Map.Layout.World(x,y);if(build.CanPlace(3,pos,out _))build.TryBuild(3,pos,out slow);}
            Check(slow && slow.Kind==TurretKind.Slow,"Unlocked turret could not build");
            Check(!build.CanPlace(3,slow.transform.position,out _),"Slow turrets can overlap");
            var monster=clone.Create(normal,slow.transform.position+Vector3.up,Quaternion.identity);float speed=monster.MoveSpeed;
            float until=Time.time+.25f;while(Time.time<until)yield return null;
            Check(Mathf.Abs(monster.MoveSpeed-speed*.65f)<.001f,"Aura did not slow monster");
            var slowEffect=monster.GetComponent<CSlowEffect>();slowEffect.Apply(.35f,.15f);Check(Mathf.Abs(monster.MoveSpeed-speed*.65f)<.001f,"Slows compounded");
            monster.transform.position=slow.transform.position+Vector3.up*8;until=Time.time+.25f;while(Time.time<until)yield return null;Check(Mathf.Abs(monster.MoveSpeed-speed)<.001f,"Slow did not expire outside aura");
            slowEffect.Apply(.5f,10);CPooledObject.Release(monster.gameObject);monster=clone.Create(normal,Vector3.zero,Quaternion.identity);Check(monster.MoveSpeed==speed,"Pooled monster retained slow");CPooledObject.Release(monster.gameObject);
            checks.Add("Actual explosive base shots splash; researched slow turret builds without overlap; aura slows, expires and resets on pooling.");
            // Data removal/reorder: effects and UI follow the list, while stable IDs preserve progress.
            var settings=new SerializedObject(research);var catalog=settings.FindProperty("catalog");catalog.GetArrayElementAtIndex(0).objectReferenceValue=null;settings.ApplyModifiedPropertiesWithoutUndo();research.RebuildCatalog();
            Check(hud.Rows.Count==5 && Mathf.Abs(collector.Interval-interval)<.001f,"Removing research left effect/UI behind");
            catalog.GetArrayElementAtIndex(0).objectReferenceValue=defs[0];settings.ApplyModifiedPropertiesWithoutUndo();research.RebuildCatalog();Check(hud.Rows.Count==6 && research.Level(defs[0])==3,"Re-adding ID lost progress");
            // Optional debug panel can be removed without impacting the underlying wallet/research.
            if(debug)
            {
            var ds=new SerializedObject(debug);var amount=(InputField)ds.FindProperty("amount").objectReferenceValue;amount.text="17";int iron=wallet.GetBalance(CurrencyType.Iron);
            debug.SendMessage("Adjust",true);Check(wallet.GetBalance(CurrencyType.Iron)==iron+17,"Debug add failed");debug.SendMessage("Adjust",false);Check(wallet.GetBalance(CurrencyType.Iron)==iron,"Debug remove failed");
            var next=(Button)ds.FindProperty("next").objectReferenceValue;
            for(int index=1;index<wallet.AccountCount;index++)
            {
                next.onClick.Invoke();var account=wallet.GetAccount(index);int balance=account.Balance;
                debug.SendMessage("Adjust",true);Check(account.Balance==balance+17,"Debug add failed: "+account.type);
                debug.SendMessage("Adjust",false);Check(account.Balance==balance,"Debug remove failed: "+account.type);
            }
            amount.text="-5";debug.SendMessage("Adjust",true);Check(wallet.GetBalance(CurrencyType.Iron)==iron,"Debug accepts negative amounts");
            UnityEngine.Object.Destroy(debug.gameObject);yield return null;Check(wallet.TryAdd(CurrencyType.Iron,1),"Debug removal broke wallet");
            }
            checks.Add("Catalog removal/re-add updates UI/effects while preserving IDs; isolated debug add/remove validates amounts and can be deleted.");
            int points=wallet.GetBalance(CurrencyType.MutationPoints);stage.NextStage();while(stage.IsTransitioning)yield return null;
            foreach(var beacon in stage.Map.Beacons)beacon.enabled=false;
            Check(research.RepeatLevels==10 && wallet.GetBalance(CurrencyType.MutationPoints)==points && research.BaseExplosiveEnabled && !slow && turret.Level==1,"Stage reset lost research or retained built turret");
            string saved=research.ExportProgress();wallet.TrySpend(CurrencyType.MutationPoints,1);Check(research.ImportProgress(saved) && research.ExportProgress()==saved,"Save round trip failed");
            Check(!research.ImportProgress("broken json"),"Invalid save accepted");research.SaveProgress(true);
            SessionState.SetString("ResearchExpected",research.ExportProgress());
            checks.Add("Planet reset retains research/points while resetting run turrets; serialized progress round-trip and malformed input checked.");
        }
        private void Finish(bool passed,string error)
        {
            EditorApplication.update-=Tick;Application.runInBackground=background;
            if(phase==1 && passed){SessionState.SetString("ResearchChecks",string.Join("\n",checks));SessionState.SetInt(ResearchTools.PhaseKey,2);}
            else
            {
                if(phase==2)checks.InsertRange(0,SessionState.GetString("ResearchChecks","").Split('\n'));
                File.WriteAllText(ResearchTools.Output+"/research-verification.json",JsonUtility.ToJson(new Result{passed=passed,error=error,checks=checks.ToArray()},true));
                SessionState.SetInt(ResearchTools.PhaseKey,0);
            }
            EditorApplication.isPlaying=false;
        }
        [Serializable]private sealed class Result{public bool passed;public string error;public string[] checks;}
    }
}
