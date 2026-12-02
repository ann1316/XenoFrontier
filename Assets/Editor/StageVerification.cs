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
using UnityEngine.UI;

namespace SpartaPlanet.Editor
{
    public sealed class StageVerification
    {
        private IEnumerator run;private double started;private bool background;
        private readonly List<string> checks=new List<string>();
        public static void Begin(){var t=new StageVerification();t.background=Application.runInBackground;Application.runInBackground=true;t.started=EditorApplication.timeSinceStartup;t.run=t.Run();EditorApplication.update+=t.Tick;}
        private void Tick(){try{if(!EditorApplication.isPlaying)throw new Exception("Play Mode interrupted");if(EditorApplication.timeSinceStartup-started>100)throw new Exception("Verification timeout");if(!run.MoveNext())Finish(true,"All stage checks passed");}catch(Exception e){Finish(false,e.ToString());}}
        private static void Check(bool value,string message){if(!value)throw new Exception(message);}
        private static string Signature(MapLayout m)
        {var s=new System.Text.StringBuilder();foreach(var b in m.Beacons)s.Append(b);for(int x=0;x<m.Width;x++)for(int y=0;y<m.Height;y++)s.Append(m.Roads[x,y]?'R':m.Blocked[x,y]?'X':'.');return s.ToString();}
        private IEnumerator Run()
        {
            var stage=UnityEngine.Object.FindAnyObjectByType<StageManager>();Check(stage,"Missing stage manager");
            while(!stage.Ready)yield return null;
            var map=stage.Map;var wallet=CurrencyManager.Instance;var inventory=WeaponInventoryManager.Instance;
            var station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();var starter=station.GetComponentInChildren<BaseTurret>();
            var build=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();var clone=build.GetComponent<CClone>();
            var collector=UnityEngine.Object.FindAnyObjectByType<ResourceCollector>();
            int generated=0;
            foreach(var env in map.Environments)foreach(int difficulty in new[]{1,3,7,15,100})for(int seed=0;seed<20;seed++)
            {
                var layout=MapLayout.Generate(33,25,1,station.transform.position,seed,difficulty,env);
                Check(layout.Validate(out string error),error);Check(layout.Beacons.Count==Mathf.Clamp(2+(difficulty-1)/2,2,6),"Beacon count mismatch");
                Check(layout.BuildSites>=30,"Not enough validated footprint sites");
                foreach(var route in layout.Routes)foreach(var point in route)Check(!layout.CanBuild(point,.6f),"Road accepts buildings");
                var repeat=MapLayout.Generate(33,25,1,station.transform.position,seed,difficulty,env);
                Check(Signature(layout)==Signature(repeat),"Same seed not deterministic");generated++;
            }
            checks.Add(generated+" generated layouts: 3 environments, 5 difficulty levels, connectivity, road protection, >=30 footprint sites and seed reproducibility.");
            var a=map.Prepare(1,100);var b=map.Prepare(1,101);Check(Signature(a)!=Signature(b),"Different seeds have identical layouts");
            foreach(var beacon in map.Beacons)beacon.enabled=false;
            starter.enabled=false;collector.enabled=false;
            var monster=map.Beacons[0].SpawnNext();Check(monster && monster.Path && monster.Path.Index==0,"Spawn did not receive route");
            Vector2 before=monster.transform.position;float until=Time.time+1.2f;
            while(Time.time<until){Check(!map.Layout.Blocked[map.Layout.Cell(monster.transform.position).x,map.Layout.Cell(monster.transform.position).y],"Monster crossed obstacle");yield return null;}
            Check(Vector2.Distance(before,monster.transform.position)>.5f && monster.Path.Index>0,"Physics path movement failed");
            // Split at an intermediate route node; children must inherit the remaining route index.
            var splitPrefab=AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_Splitter"));
            var route0=map.Layout.Routes[0];var split=clone.Create(splitPrefab,route0[3],Quaternion.identity);split.Initialize(station);split.ConfigureRoute(route0,1);split.Path.SetRoute(route0,3);
            split.TakeDamage(100000);yield return null;
            var fragments=UnityEngine.Object.FindObjectsByType<Monster>().Where(m=>m.IsFragment).ToArray();
            Check(fragments.Length==2 && fragments.All(m=>m.Path.Index>=3),"Fragments lost parent route");
            checks.Add("Real Rigidbody2D/CTransform movement follows route; splitter fragments inherit remaining path.");
            var next=UnityEngine.Object.FindAnyObjectByType<StageHUD>().transform.Find("StagePanel/NextMap").GetComponent<Button>();
            for(int iteration=0;iteration<6;iteration++)
            {
                collector.enabled=false;foreach(var beacon in map.Beacons)beacon.enabled=false;
                wallet.TryAdd(CurrencyType.Iron,500);wallet.TryAdd(CurrencyType.MutationPoints,10);
                inventory.Add(WeaponKind.RapidFire,1);inventory.Add(WeaponKind.Venom,2);
                Check(inventory.TryEquip(starter.Equipment,0,WeaponKind.RapidFire,1),"Unable to prepare equipped weapon");starter.SetLevel(4);station.TakeDamage(20);
                BaseTurret built=null;
                for(int x=2;x<map.Layout.Width-2 && !built;x++)for(int y=2;y<map.Layout.Height-2 && !built;y++)
                {var pos=map.Layout.World(x,y);if(build.CanPlace(0,pos,out _))build.TryBuild(0,pos,out built);}
                Check(built,"No valid real construction site");
                foreach(var beacon in map.Beacons)Check(!build.CanPlace(0,beacon.transform.position,out _),"Beacon road accepted construction");
                int researchPoints=wallet.GetBalance(CurrencyType.MutationPoints);
                int oldStage=stage.CurrentStage,oldSeed=stage.CurrentSeed;next.onClick.Invoke();next.onClick.Invoke();
                Check(stage.CurrentStage==oldStage+1 && stage.IsTransitioning,"Double reset advanced twice or transition failed");
                while(stage.IsTransitioning)yield return null;
                collector.enabled=false;foreach(var beacon in map.Beacons)beacon.enabled=false;
                Check(stage.CurrentSeed!=oldSeed,"Seed was reused");
                Check(map.Layout.Environment.kind==(EnvironmentKind)((stage.CurrentStage-1)%3),"Environment did not cycle");
                Check(UnityEngine.Object.FindObjectsByType<BaseTurret>().Length==1 && !built,"Built turrets survived reset");
                Check(!build.Selected && !build.IsBuilding && starter.Level==1 && station.CurrentHP==station.MaxHP,"Selection, upgrade or base HP did not reset");
                for(int slot=0;slot<3;slot++)Check(!starter.Equipment.Get(slot).equipped,"Equipment survived reset");
                for(int kind=0;kind<3;kind++)for(int grade=1;grade<=5;grade++)Check(inventory.Count((WeaponKind)kind,grade)==0,"Inventory survived reset");
                for(int i=0;i<wallet.AccountCount;i++){var account=wallet.GetAccount(i);if(account.type==CurrencyType.MutationPoints){Check(account.Balance==researchPoints,"Research points were reset");continue;}Check(account.Balance==account.startingAmount && account.TotalEarned==0,"Run currency survived reset");}
                Check(Monster.Active.Count==0 && UnityEngine.Object.FindObjectsByType<TurretBullet>().Length==0 && UnityEngine.Object.FindObjectsByType<WeaponPickup>().Length==0,"Combat leftovers survived reset");
                Check(UnityEngine.Object.FindObjectsByType<MonsterBeacon>().Length==map.Layout.Beacons.Count,"Old beacons survived reset");
                Check(UnityEngine.Object.FindObjectsByType<Transform>().Count(t=>t.name=="GeneratedMap")==1,"Generated roots leaked");
                var spawned=map.Beacons[0].SpawnNext();Check(spawned.MaxHP>30,"Difficulty did not increase HP");
                spawned.gameObject.SetActive(false);UnityEngine.Object.Destroy(spawned.gameObject);yield return null;
                if(iteration<3){Canvas.ForceUpdateCanvases();ScreenCapture.CaptureScreenshot(StageTools.Output+"/"+map.Layout.Environment.kind+".png");yield return null;}
            }
            starter.enabled=true;collector.enabled=true;foreach(var beacon in map.Beacons)beacon.enabled=true;
            checks.Add("6 reset-button transitions: environment/seed/difficulty, double-click guard, turret/item/equipment/currency/HP resets, no old map or combat objects.");
        }
        private void Finish(bool passed,string message)
        {
            EditorApplication.update-=Tick;Application.runInBackground=background;
            Directory.CreateDirectory(StageTools.Output);File.WriteAllText(StageTools.Output+"/verification.json",JsonUtility.ToJson(new Result{passed=passed,message=message,checks=checks.ToArray()},true));
            Debug.Log("Stage verification: "+message);EditorApplication.isPlaying=false;if(Application.isBatchMode)EditorApplication.delayCall+=()=>EditorApplication.Exit(passed?0:1);
        }
        [Serializable]private class Result{public bool passed;public string message;public string[] checks;}
    }
}
