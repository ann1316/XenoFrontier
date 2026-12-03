using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.World;
using UnityEditor;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class SaveVerification
    {
        private static IEnumerator routine;
        private static double deadline;
        private static readonly List<string> checks=new List<string>();
        static SaveVerification(){EditorApplication.update+=Tick;}
        public static void Begin()
        {
            checks.Clear();checks.AddRange(SessionState.GetString("SpartaPlanet.Save.Checks","").Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries));
            deadline=EditorApplication.timeSinceStartup+60;Application.runInBackground=true;Time.timeScale=0;routine=Run();
        }
        private static void Tick()
        {
            if(routine==null || !EditorApplication.isPlaying)return;
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Save verification timeout.");
                if(!routine.MoveNext())routine=null;
            }
            catch(Exception e){routine=null;Finish(false,e.ToString());}
        }
        private static T Find<T>() where T:UnityEngine.Object=>UnityEngine.Object.FindAnyObjectByType<T>();
        private static void Check(bool condition,string message){if(!condition)throw new Exception(message);checks.Add(message);}
        private static void Next(int phase)
        {
            SessionState.SetString("SpartaPlanet.Save.Checks",string.Join("\n",checks));
            SessionState.SetInt(SaveTools.PhaseKey,phase);EditorApplication.isPlaying=false;
        }
        private static void Finish(bool passed,string error="")
        {
            Directory.CreateDirectory(SaveTools.Output);
            File.WriteAllText(SaveTools.Output+"/verification.json",JsonUtility.ToJson(new Result {passed=passed,error=error,checks=checks.ToArray()},true));
            SessionState.SetInt(SaveTools.PhaseKey,0);SessionState.SetBool(SaveTools.TestKey,false);
            Time.timeScale=1;EditorApplication.isPlaying=false;
        }
        [Serializable] private sealed class Result{public bool passed;public string error;public string[] checks;}
        [Serializable] private sealed class Envelope{public string payload;}
        private static SaveManager.Progress Disk(SaveManager save)=>JsonUtility.FromJson<SaveManager.Progress>(JsonUtility.FromJson<Envelope>(File.ReadAllText(save.SavePath)).payload);
        private static Vector2 Free(TurretConstructionManager build,int plan)
        {
            for(float y=-15;y<15;y+=.5f)for(float x=-15;x<15;x+=.5f)
                if(build.CanPlace(plan,new Vector2(x,y),out _))return new Vector2(x,y);
            throw new Exception("No valid deployment location.");
        }
        private static void Freeze()
        {
            foreach(var beacon in Find<StageManager>().Map.Beacons)beacon.enabled=false;
            foreach(var turret in UnityEngine.Object.FindObjectsByType<BaseTurret>())turret.enabled=false;
            Find<ResourceCollector>().enabled=false;
        }
        private static IEnumerator Run()
        {
            var save=Find<SaveManager>();var stage=Find<StageManager>();
            while(!save.IsReady)yield return null;
            Freeze();
            var wallet=Find<CurrencyManager>();var inventory=Find<TurretInventoryManager>();var research=Find<PermanentUpgradeManager>();
            var build=Find<TurretConstructionManager>();var station=Find<DefenseBase>();var collector=Find<ResourceCollector>();
            var starter=station.GetComponentInChildren<BaseTurret>();var hud=Find<SaveHUD>();
            int phase=SessionState.GetInt(SaveTools.PhaseKey,0);
            if(phase==1)
            {
                Check(!save.LoadedExisting && inventory.Find("legacy")?.Grade==2 && wallet.GetBalance(CurrencyType.MutationPoints)==40,"First launch migrates previous turret and research saves");
                Check(File.Exists(save.SavePath) && File.Exists(save.BackupPath),"Initial coherent save and backup are created");
                stage.NextStage();while(!stage.Ready)yield return null;
                yield return null;stage.NextStage();while(!stage.Ready)yield return null;Freeze();
                Check(stage.CurrentStage==3,"Prepare stage 3 for a real restart");
                Check(inventory.ImportProgress("{\"version\":1,\"items\":[{\"id\":\"deployed\",\"kind\":0,\"grade\":3,\"upgradeLevel\":4},{\"id\":\"stored\",\"kind\":1,\"grade\":2,\"upgradeLevel\":2}]}"),"Prepare graded/upgraded inventory");
                wallet.TryAdd(CurrencyType.MutationPoints,500);
                Check(research.TryPurchase(research.Catalog[0]) && research.TryPurchase(research.Catalog[0]),"Prepare permanent research progress");
                wallet.RestoreAccount(CurrencyType.Iron,1234,2000);wallet.RestoreAccount(CurrencyType.ResearchSpecimens,567,900);wallet.RestoreAccount(CurrencyType.MutationPoints,890,1200);
                Check(build.TryDeploy("deployed",Free(build,0),out var turret),"Prepare a real deployed turret");
                turret.enabled=false;turret.RestoreCooldown(.35f);
                starter.SetLevel(5);starter.RestoreCooldown(.4f);station.RestoreSnapshot(743);collector.RestoreProgress(1.25f);
                var monsterPrefab=AssetDatabase.LoadAssetAtPath<Monster>(CombatEditorTypes.PrefabPath("Monster_Heavy"));
                var route=stage.Map.Layout.Routes[0];
                var monster=build.GetComponent<CClone>().Create(monsterPrefab,route[2],Quaternion.identity);
                monster.Initialize(station);monster.ConfigureRoute(route,3);monster.Path.SetRoute(route,2);monster.TakeDamage(7);
                monster.GetComponent<CDamageOverTime>().Apply(2);monster.GetComponent<CSlowEffect>().Apply(.2f,2);
                stage.Map.Beacons[0].RestoreProgress(2.25f,7);
                var camera=Find<CameraController>();camera.RestoreView(new Vector3(1,1,camera.transform.position.z),7);
                SessionState.SetString("SpartaPlanet.Save.Expected",JsonUtility.ToJson(save.Capture()));
                File.WriteAllText(SaveTools.Output+"/save-location.txt",save.SavePath);
                // No explicit save: exiting Play Mode exercises OnApplicationQuit.
                Next(2);yield break;
            }
            if(phase==2)
            {
                var expected=JsonUtility.FromJson<SaveManager.Progress>(SessionState.GetString("SpartaPlanet.Save.Expected",""));
                Check(save.LoadedExisting && stage.CurrentStage==expected.stage && stage.CurrentSeed==expected.seed,"Quit/restart restores stage, difficulty and identical map seed");
                foreach(var a in expected.accounts)Check(wallet.GetBalance(a.type)==a.balance && wallet.GetTotalEarned(a.type)==a.earned,"Restore currency balance and lifetime total: "+a.type);
                Check(inventory.Count==2 && inventory.Find("deployed").Grade==3 && inventory.Find("deployed").UpgradeLevel==4 && inventory.Find("stored").UpgradeLevel==2,"Restore inventory identities, grades and run upgrade levels");
                var turret=inventory.Find("deployed").Deployed;
                Check(turret && Vector3.Distance(turret.transform.position,expected.deployments[0].position)<.001f && turret.Level==4,"Restore exact turret deployment and applied level");
                Check(station.CurrentHP==743 && starter.Level==5 && research.RepeatLevels==2,"Restore base health, base turret upgrades and permanent research");
                Check(Mathf.Abs(collector.Elapsed-1.25f)<.001f,"Restore partial mining cycle");
                var monster=Monster.Active.Single();
                Check(monster.Kind==MonsterKind.Heavy && monster.CurrentHP==expected.monsters[0].health && monster.Path.Index==2 && Vector3.Distance(monster.transform.position,expected.monsters[0].position)<.001f,"Restore active monster type, health, position and route progress without paying kill rewards");
                Check(monster.GetComponent<CDamageOverTime>().IsPoisoned && Mathf.Abs(monster.GetComponent<CSlowEffect>().Multiplier-.8f)<.001f,"Restore remaining poison and slow effects");
                Check(stage.Map.Beacons[0].NextType==7 && Mathf.Abs(stage.Map.Beacons[0].Elapsed-2.25f)<.001f,"Restore beacon spawn timer and next monster type");
                Check(Vector3.Distance(Find<CameraController>().transform.position,expected.cameraPosition)<.001f && Mathf.Abs(Camera.main.orthographicSize-expected.cameraSize)<.001f,"Restore camera position and zoom");
                wallet.TryAdd(CurrencyType.Iron,1);
                double wait=EditorApplication.timeSinceStartup+3;
                while(EditorApplication.timeSinceStartup<wait && Disk(save).accounts.First(a=>a.type==CurrencyType.Iron).balance!=1235)yield return null;
                Check(Disk(save).accounts.First(a=>a.type==CurrencyType.Iron).balance==1235,"Debounced automatic save writes gameplay changes without an explicit call");
                wallet.TryAdd(CurrencyType.Iron,1);save.SendMessage("OnApplicationPause",true);
                Check(Disk(save).accounts.First(a=>a.type==CurrencyType.Iron).balance==1236,"Background/pause callback saves immediately");
                hud.NewGameButton.onClick.Invoke();Check(hud.ConfirmationOpen && inventory.Count==2,"New Game first opens confirmation without clearing progress");
                hud.CancelButton.onClick.Invoke();Check(!hud.ConfirmationOpen && inventory.Count==2,"Cancelling reset preserves progress");
                hud.NewGameButton.onClick.Invoke();hud.ConfirmButton.onClick.Invoke();
                while(!save.IsReady)yield return null;Freeze();
                Check(stage.CurrentStage==1 && inventory.Count==0 && research.RepeatLevels==0 && station.CurrentHP==station.MaxHP && starter.Level==1,"Confirm reset clears stage, all turrets, research and run upgrades");
                Check(wallet.GetBalance(CurrencyType.Iron)==0 && wallet.GetBalance(CurrencyType.ResearchSpecimens)==0 && wallet.GetBalance(CurrencyType.MutationPoints)==0 && Monster.Active.Count==0,"Full reset clears every currency and all active monsters");
                Check(!PlayerPrefs.HasKey("SpartaPlanet.Turrets.v1.Verification") && !PlayerPrefs.HasKey("SpartaPlanet.Research.v1.Verification"),"Full reset also removes legacy saves; unrelated PlayerPrefs are not deleted");
                Check(File.ReadAllText(save.SavePath)==File.ReadAllText(save.BackupPath),"Reset replaces both primary and backup so old progress cannot reappear");
                Next(3);yield break;
            }
            if(phase==3)
            {
                Check(save.LoadedExisting && inventory.Count==0 && research.RepeatLevels==0 && stage.CurrentStage==1 && wallet.GetBalance(CurrencyType.MutationPoints)==0,"Restart after full reset stays a fresh game");
                wallet.TryAdd(CurrencyType.Iron,345);Check(save.SaveNow() && save.SaveNow(),"Prepare matching valid primary and backup");
                Next(4);yield break;
            }
            if(phase==4)
            {
                Check(save.LoadedExisting && save.RecoveredBackup && wallet.GetBalance(CurrencyType.Iron)==345,"Corrupt primary automatically recovers the last valid backup");
                Next(5);yield break;
            }
            if(phase==5)
            {
                Check(save.SavingBlocked && !save.SaveNow() && File.ReadAllText(save.SavePath)=="broken primary" && File.ReadAllText(save.BackupPath)=="broken backup","Two corrupt files are preserved and never silently overwritten by autosave");
                Check(save.ResetAllProgress(),"Explicit reset recovers from an unreadable save");
                while(!save.IsReady)yield return null;Freeze();
                Check(!save.SavingBlocked && inventory.Count==0 && save.SaveNow(),"A fresh game is saved successfully after corruption reset");
                Next(6);yield break;
            }
            Check(save.LoadedExisting && !save.SavingBlocked && inventory.Count==0 && stage.CurrentStage==1,"Final clean restart loads the reset progress successfully");
            Check(save.SavePath.Contains(".Verification."),"All save/reset tests used an isolated verification file");
            Canvas.ForceUpdateCanvases();hud.NewGameButton.onClick.Invoke();
            int frame=Time.frameCount;while(Time.frameCount<frame+3)yield return null;
            ScreenCapture.CaptureScreenshot(SaveTools.Output+"/reset-confirmation.png");
            frame=Time.frameCount;while(Time.frameCount<frame+3)yield return null;
            hud.CancelButton.onClick.Invoke();Finish(true);
        }
    }
}
