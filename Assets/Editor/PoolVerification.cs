using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.World;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace SpartaPlanet.Editor
{
    public static class PoolSetup
    {
        public static void Setup()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode first.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            EditorSceneManager.SaveScene(scene,StageTools.Output+"/Before-Pooling.unity",true);
            foreach(string name in new[]{"Monster_Normal","Monster_Heavy","Monster_Splitter","Monster_Fragment","TurretBullet"})
            {
                string path=ArsenalSetup.PrefabPath(name);var root=PrefabUtility.LoadPrefabContents(path);
                try{if(!root.GetComponent<CPooledObject>())root.AddComponent<CPooledObject>();PrefabUtility.SaveAsPrefabAsset(root,path);}finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            if(!UnityEngine.Object.FindAnyObjectByType<PoolManager>())Undo.RegisterCreatedObjectUndo(new GameObject("PoolManager",typeof(PoolManager)),"Add pool manager");
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            File.WriteAllText(StageTools.Output+"/pool-setup.txt","Pool manager and five reusable prefabs configured.");
        }
    }
    public sealed class PoolVerification
    {
        private IEnumerator run;private double started;private bool background;private readonly List<string> checks=new List<string>();
        public static void Begin(){var t=new PoolVerification();t.started=EditorApplication.timeSinceStartup;t.background=Application.runInBackground;Application.runInBackground=true;t.run=t.Run();EditorApplication.update+=t.Tick;}
        private void Tick(){try{if(!EditorApplication.isPlaying)throw new Exception("Play interrupted");if(EditorApplication.timeSinceStartup-started>100)throw new Exception("Timeout");if(!run.MoveNext())Finish(true,"");}catch(Exception e){Finish(false,e.ToString());}}
        private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        private IEnumerator Run()
        {
            var stage=UnityEngine.Object.FindAnyObjectByType<StageManager>();while(!stage.Ready)yield return null;
            foreach(var beacon in stage.Map.Beacons)beacon.enabled=false;
            foreach(var turret in UnityEngine.Object.FindObjectsByType<BaseTurret>())turret.enabled=false;
            var pool=PoolManager.Instance;Check(pool,"Pool missing");var clone=pool.GetComponent<CClone>();var station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();
            var normal=AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_Normal"));
            var bulletPrefab=AssetDatabase.LoadAssetAtPath<TurretBullet>(ArsenalSetup.PrefabPath("TurretBullet"));
            Monster previous=null;int created=pool.CreatedCount;
            for(int i=0;i<100;i++)
            {
                var m=clone.Create(normal,Vector3.zero,Quaternion.identity);m.Initialize(station);
                m.ConfigureRoute(new[]{Vector2.up},10,new MonsterStatBonus{hp=7,attackDamage=2});int expected=Mathf.RoundToInt(m.BaseMaxHP*(1+.18f*9)+7);
                Check(m.MaxHP==expected,"Difficulty was compounded");m.ConfigureRoute(new[]{Vector2.up},10,new MonsterStatBonus{hp=7,attackDamage=2});Check(m.MaxHP==expected,"Repeated config compounded stats");
                m.GetComponent<CDamageOverTime>().Apply(5);m.TakeDamage(1);if(previous)Check(m==previous,"Monster not reused");previous=m;
                CPooledObject.Release(m.gameObject);CPooledObject.Release(m.gameObject);
                Check(!m.isActiveAndEnabled && !m.GetComponent<CDamageOverTime>().IsPoisoned && m.Path.Complete,"Return retained status/route");
            }
            Check(pool.CreatedCount-created==1 && pool.StoredCount==1 && pool.ActiveCount==0,"Duplicate return or unbounded allocation");
            var reused=clone.Create(normal,Vector3.zero,Quaternion.identity);reused.Initialize(station);reused.ConfigureRoute(null,1);
            Check(reused.MaxHP==reused.BaseMaxHP && reused.CurrentHP==reused.MaxHP && !reused.IsDead,"Base stats/HP not restored");
            checks.Add("100 monster leases reuse one object; idempotent stat calculation, stage-1 restoration, poison/path/death reset, duplicate return guard.");
            var chainPrefab=CombatEditorTypes.BulletPrefab(TurretKind.Chain);var bullet=clone.Create(chainPrefab,Vector3.left*2,Quaternion.identity);bullet.Launch(reused,10,10,station);bullet.Configure(TurretKind.Chain,1,3,3,1.2f,5);
            int version=reused.SpawnVersion;CPooledObject.Release(reused.gameObject);
            var replacement=clone.Create(normal,Vector3.zero,Quaternion.identity);replacement.Initialize(station);
            Check(replacement==reused && replacement.SpawnVersion!=version,"Lease version not changed");
            int frame=Time.frameCount;while(Time.frameCount<frame+2)yield return null;
            Check(!bullet.isActiveAndEnabled && replacement.CurrentHP==replacement.MaxHP,"Stale projectile hit a recycled monster");
            var second=clone.Create(chainPrefab,Vector3.zero,Quaternion.identity);Check(second==bullet,"Bullet not reused");
            replacement.Initialize(null);second.Launch(replacement,10,10,station);second.Configure(TurretKind.Chain,0,0,1,1,0);
            float hitDeadline=Time.time+1f;while(second.isActiveAndEnabled && Time.time<hitDeadline)yield return null;
            Check(!second.isActiveAndEnabled && replacement.CurrentHP==replacement.MaxHP-10 && !replacement.GetComponent<CDamageOverTime>().IsPoisoned,
                "Reused bullet failed: HP="+replacement.CurrentHP+"/"+replacement.MaxHP+", active="+second.isActiveAndEnabled+", poisoned="+replacement.GetComponent<CDamageOverTime>().IsPoisoned);
            checks.Add("Stale target generation rejected; reused chain bullet resets into a one-target non-poison projectile.");
            CPooledObject.Release(replacement.gameObject);
            for(int i=0;i<2;i++)
            {
                var m=clone.Create(normal,Vector3.zero,Quaternion.identity);
                var drop=m.GetComponent<CWeaponDrop>();var settings=new SerializedObject(drop);
                settings.FindProperty("chance").floatValue=1;settings.ApplyModifiedPropertiesWithoutUndo();
                Check(drop.Roll() && !drop.Roll(),"Weapon drop did not reset per spawn or rolled twice");
                CPooledObject.Release(m.gameObject);
            }
            checks.Add("Weapon drop can roll again after reuse, once per spawn.");
            // Exercise splitter children, then reclaim all without granting stage-transition rewards.
            var splitter=clone.Create(AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_Splitter")),Vector3.zero,Quaternion.identity);
            splitter.Initialize(station);splitter.ConfigureRoute(new[]{Vector2.one,Vector2.up},3);splitter.TakeDamage(100000);
            Check(!splitter.isActiveAndEnabled && Monster.Active.Count==2,"Splitter did not return/spawn two children");
            foreach(var m in Monster.Active.ToArray())CPooledObject.Release(m.gameObject);
            for(int i=0;i<12;i++)
            {
                var m=clone.Create(normal,Vector3.zero,Quaternion.identity);m.Initialize(station);m.ConfigureRoute(new[]{Vector2.up},i+1);
                var b=clone.Create(bulletPrefab,Vector3.left,Quaternion.identity);b.Launch(m,10,10,station);
                stage.NextStage();while(stage.IsTransitioning)yield return null;
                foreach(var beacon in stage.Map.Beacons)beacon.enabled=false;
                Check(pool.ActiveCount==0 && Monster.Active.Count==0,"Stage reset retained active pooled objects");
                Check(pool.StoredCount<=5*128,"Pool grew past capacity");
            }
            checks.Add("Splitter children and 12 stage resets return active combat objects; inactive pool remains bounded.");
            foreach(string name in new[]{"Normal","Heavy","Splitter","Fragment"})
            {
                var prefab=AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_"+name));
                var m=clone.Create(prefab,Vector3.zero,Quaternion.identity);m.ConfigureRoute(null,3);
                Check(m.MaxHP==Mathf.RoundToInt(m.BaseMaxHP*1.36f),name+" base stats were lost");
                CPooledObject.Release(m.gameObject);m=clone.Create(prefab,Vector3.zero,Quaternion.identity);
                Check(m.MaxHP==m.BaseMaxHP && m.CurrentHP==m.MaxHP,name+" reuse did not restore base stats");
                CPooledObject.Release(m.gameObject);
            }
            checks.Add("Normal, heavy, splitter and fragment preserve their own prefab base stats after difficulty changes.");
            var burst=new List<Monster>();
            for(int i=0;i<140;i++)burst.Add(clone.Create(normal,Vector3.zero,Quaternion.identity));
            foreach(var m in burst)CPooledObject.Release(m.gameObject);
            frame=Time.frameCount;while(Time.frameCount<frame+2)yield return null;
            Check(pool.ActiveCount==0 && pool.StoredCount==134,"Inactive per-prefab capacity was not enforced");
            checks.Add("140-monster burst returns at most 128 normals plus 6 stored objects from other prefabs.");
        }
        private void Finish(bool passed,string error){EditorApplication.update-=Tick;Application.runInBackground=background;File.WriteAllText(StageTools.Output+"/pool-verification.json",JsonUtility.ToJson(new Result{passed=passed,error=error,checks=checks.ToArray()},true));EditorApplication.isPlaying=false;}
        [Serializable]private class Result{public bool passed;public string error;public string[] checks;}
    }
}
