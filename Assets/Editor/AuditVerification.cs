using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using SpartaPlanet.World;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEditor;
using UnityEngine;

namespace SpartaPlanet.Editor
{
    public sealed class AuditVerification
    {
        private IEnumerator run;private double started;private bool background;
        private Result result=new Result();
        [Serializable]private class Result
        {
            public bool completed;public string error;public bool attackBoundaryPass,spriteValidationPass,eventSubscriptionsStable;
            public bool pointerDataReused,mapOwnershipCleanup; public int cycles,retainedLayouts,minimumSprites,maximumSprites,materialCountBefore,materialCountAfter;
            public long managedBytesBefore,managedBytesAfter;public float finalMonsterDistance;
        }
        public static void Begin(){var t=new AuditVerification();t.started=EditorApplication.timeSinceStartup;t.background=Application.runInBackground;Application.runInBackground=true;t.run=t.Run();EditorApplication.update+=t.Tick;}
        private void Tick(){try{if(!EditorApplication.isPlaying)throw new Exception("Play Mode interrupted");if(EditorApplication.timeSinceStartup-started>120)throw new Exception("Audit timeout");if(!run.MoveNext()){result.completed=true;Finish();}}catch(Exception e){result.error=e.ToString();Finish();}}
        private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        private static int Subscribers(object obj,string name)=>((Delegate)obj.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(obj))?.GetInvocationList().Length??0;
        private static WeakReference Remember(MapManager map)=>new WeakReference(map.Layout);
        private static void Collect(){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}
        private static void Freeze(MapManager map){foreach(var beacon in map.Beacons)beacon.enabled=false;foreach(var collector in UnityEngine.Object.FindObjectsByType<ResourceCollector>())collector.enabled=false;foreach(var turret in UnityEngine.Object.FindObjectsByType<BaseTurret>())turret.enabled=false;}
        private IEnumerator Run()
        {
            var stage=UnityEngine.Object.FindAnyObjectByType<StageManager>();while(!stage.Ready)yield return null;
            var map=stage.Map;Freeze(map);
            var station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();var construction=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();
            var prefab=AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_Normal"));
            Vector2 center=station.transform.position;
            var monster=construction.GetComponent<CClone>().Create(prefab,center+Vector2.right*2,Quaternion.identity);
            monster.Initialize(station);monster.ConfigureRoute(new[]{center+Vector2.right*2,center+Vector2.right,center},1);
            float until=Time.time+1.3f;while(Time.time<until)yield return null;
            result.finalMonsterDistance=Vector2.Distance(monster.transform.position,center);
            result.attackBoundaryPass=result.finalMonsterDistance>=1.44f;
            monster.gameObject.SetActive(false);UnityEngine.Object.Destroy(monster.gameObject);yield return null;
            // Remove a sprite reference only on a temporary scene clone, never alter the prefab asset.
            var mapConfig=new SerializedObject(map);var tile=(SpriteRenderer)mapConfig.FindProperty("tilePrefab").objectReferenceValue;
            var temp=construction.GetComponent<CClone>().Create(tile,Vector3.zero,Quaternion.identity);temp.sprite=null;
            mapConfig.FindProperty("tilePrefab").objectReferenceValue=temp;mapConfig.ApplyModifiedPropertiesWithoutUndo();
            try{map.Prepare(stage.CurrentStage+1,9);result.spriteValidationPass=false;}catch(InvalidOperationException){result.spriteValidationPass=true;}
            mapConfig.Update();mapConfig.FindProperty("tilePrefab").objectReferenceValue=tile;mapConfig.ApplyModifiedPropertiesWithoutUndo();UnityEngine.Object.Destroy(temp.gameObject);yield return null;
            var wallet=CurrencyManager.Instance;var inventory=WeaponInventoryManager.Instance;
            var arsenal=UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>();var currency=UnityEngine.Object.FindAnyObjectByType<CurrencyHUD>();var stageHUD=UnityEngine.Object.FindAnyObjectByType<StageHUD>();
            var counts=new[]{Subscribers(wallet,"Changed"),Subscribers(inventory,"Changed"),Subscribers(construction,"Changed"),Subscribers(stage,"Changed")};
            for(int i=0;i<25;i++){arsenal.enabled=false;currency.enabled=false;stageHUD.enabled=false;arsenal.enabled=true;currency.enabled=true;stageHUD.enabled=true;}
            result.eventSubscriptionsStable=counts.SequenceEqual(new[]{Subscribers(wallet,"Changed"),Subscribers(inventory,"Changed"),Subscribers(construction,"Changed"),Subscribers(stage,"Changed")});
                        var pointer=construction.GetComponent<CPointerInput>();pointer.IsOverUI(Vector2.zero);
            var pointerField=typeof(CPointerInput).GetField("pointerEvent",BindingFlags.Instance|BindingFlags.NonPublic);var reused=pointerField.GetValue(pointer);
            for(int i=0;i<100;i++)pointer.IsOverUI(Vector2.one*i);
            result.pointerDataReused=ReferenceEquals(reused,pointerField.GetValue(pointer));
            var oldLayouts=new List<WeakReference>();result.minimumSprites=int.MaxValue;
            // Warm up three environments before measuring. Compare retained objects, not reserved heap capacity.
            for(int i=0;i<39;i++)
            {
                if(i==3){Collect();result.managedBytesBefore=GC.GetTotalMemory(true);result.materialCountBefore=Resources.FindObjectsOfTypeAll<Material>().Length;}
                if(i>=3)oldLayouts.Add(Remember(map));
                stage.NextStage();while(stage.IsTransitioning)yield return null;Freeze(map);yield return null;
                var root=GameObject.Find("GeneratedMap");Check(root,"Missing generated map");
                Check(UnityEngine.Object.FindObjectsByType<Transform>().Count(t=>t.name=="GeneratedMap")==1,"Generated maps accumulated");
                Check(Monster.Active.Count==0,"Static monster registry retained old objects");
                Check(UnityEngine.Object.FindObjectsByType<Monster>(FindObjectsInactive.Include).Length==0,"Old monster survived cleanup");
                Check(UnityEngine.Object.FindObjectsByType<MonsterBeacon>().Length==map.Layout.Beacons.Count,"Beacon count leaked");
                if(i>=3){int sprites=root.GetComponentsInChildren<SpriteRenderer>().Length;result.minimumSprites=Math.Min(result.minimumSprites,sprites);result.maximumSprites=Math.Max(result.maximumSprites,sprites);result.cycles++;}
            }
            Collect();result.managedBytesAfter=GC.GetTotalMemory(true);result.materialCountAfter=Resources.FindObjectsOfTypeAll<Material>().Length;
                        result.retainedLayouts=oldLayouts.Count(w=>w.IsAlive);
            UnityEngine.Object.Destroy(map);yield return null;yield return null;
            result.mapOwnershipCleanup=!GameObject.Find("GeneratedMap");
        }
        private void Finish(){EditorApplication.update-=Tick;Application.runInBackground=background;Directory.CreateDirectory(StageTools.Output);File.WriteAllText(StageTools.Output+"/audit.json",JsonUtility.ToJson(result,true));Debug.Log("Audit completed: "+result.completed);EditorApplication.isPlaying=false;}
    }
}
