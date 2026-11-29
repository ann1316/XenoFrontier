using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SpartaPlanet.Combat.Editor
{
    public sealed class DefenseVerification
    {
        private readonly List<string> checks = new List<string>();
        private readonly List<float> spawnTimes = new List<float>();
        private readonly List<string> spawnKinds = new List<string>();
        private IEnumerator routine;
        private bool finished, previousBackground;
        private double wallStart;
        private DefenseBase station;
        private BaseTurret turret;
        private MonsterBeacon beacon;
        public static void Begin()
        {
            var test = new DefenseVerification(); test.previousBackground = Application.runInBackground;
            Application.runInBackground = true; test.wallStart = EditorApplication.timeSinceStartup;
            test.routine = test.Run(); EditorApplication.update += test.Tick;
        }
        private void Tick()
        {
            if (finished) return;
            try
            {
                if (!EditorApplication.isPlaying) throw new Exception("Play Mode stopped before verification finished.");
                if (EditorApplication.timeSinceStartup - wallStart > 100) throw new Exception("Verification timed out.");
                if (!routine.MoveNext()) Finish(true,"All combat checks passed.");
            }
            catch(Exception e){Finish(false,e.ToString());}
        }
        private static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        private static Monster Prefab(string name)=>AssetDatabase.LoadAssetAtPath<Monster>(SpartaPlanet.Editor.CurrencySetup.MonsterPath(name));
        private Monster Spawn(string name,Vector2 offset)
        {
            var m=beacon.GetComponent<CClone>().Create(Prefab(name),station.transform.position+(Vector3)offset,Quaternion.identity);m.Initialize(station);return m;
        }
        private static void Clear()
        {
            foreach(var m in UnityEngine.Object.FindObjectsByType<Monster>())UnityEngine.Object.Destroy(m.gameObject);
            foreach(var b in UnityEngine.Object.FindObjectsByType<TurretBullet>())UnityEngine.Object.Destroy(b.gameObject);
        }
        private IEnumerator Run()
        {
            station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();turret=UnityEngine.Object.FindAnyObjectByType<BaseTurret>();beacon=UnityEngine.Object.FindAnyObjectByType<MonsterBeacon>();
            Check(station&&turret&&beacon,"Missing scene references.");
            beacon.enabled=false;turret.enabled=false;Clear();yield return null;
            Check(station.CurrentHP==1000,"Base initial HP");
            Check(beacon.GetComponent<CClone>() && turret.GetComponent<CClone>(), "Scene creators are missing CClone.");
            var cloning = beacon.GetComponent<CClone>();
            bool rejectedNull = false;
            try { cloning.Create<GameObject>(null, Vector3.zero, Quaternion.identity); }
            catch (ArgumentNullException) { rejectedNull = true; }
            Check(rejectedNull, "CClone must reject a missing prefab.");
            Vector3 clonePosition = station.transform.position + new Vector3(4, 0, 0);
            Quaternion cloneRotation = Quaternion.Euler(0, 0, 37);
            var sample = cloning.Create(Prefab("Normal").gameObject, clonePosition, cloneRotation);
            Check(sample != Prefab("Normal").gameObject && sample.transform.parent == null, "Clone must be independent and unparented.");
            Check(Vector3.Distance(sample.transform.position, clonePosition) < 0.001f && Quaternion.Angle(sample.transform.rotation, cloneRotation) < 0.01f, "CClone must preserve the requested world pose.");
            Check(sample.transform.localScale == Prefab("Normal").transform.localScale, "CClone must retain prefab scale.");
            UnityEngine.Object.Destroy(sample);
            yield return null;
            checks.Add("CClone supports GameObject and typed Component prefabs, rejects null, and preserves world pose/scale without inheriting creator scale.");
            foreach (string name in new[] { "Normal", "Heavy", "Splitter", "Fragment" })
            {
                var mover = Spawn(name, new Vector2(4, 0));
                var rb = mover.GetComponent<Rigidbody2D>();
                Check(mover.GetComponent<CClone>(), name + " is missing CClone.");
                Check(mover.GetComponent<CTransform>() && rb, name + " is missing CTransform/Rigidbody2D.");
                Check(rb.bodyType == RigidbodyType2D.Kinematic && rb.gravityScale == 0, name + " has incorrect physics settings.");
                Vector2 startPos = rb.position;
                float finish = Time.time + 0.5f;
                while (Time.time < finish) yield return null;
                float travelled = Vector2.Distance(startPos, rb.position);
                Check(Mathf.Abs(travelled - mover.MoveSpeed * 0.5f) < 0.12f, name + " CTransform speed mismatch.");
                UnityEngine.Object.Destroy(mover.gameObject);
                yield return null;
            }
            var boundary = Spawn("Normal", new Vector2(1.46f, 0));
            float boundaryEnd = Time.time + 0.15f;
            while (Time.time < boundaryEnd) yield return null;
            float remaining = Vector2.Distance(boundary.GetComponent<Rigidbody2D>().position, station.transform.position);
            Check(Mathf.Abs(remaining - 1.45f) < 0.002f, "Monster overshot the Base attack boundary.");
            UnityEngine.Object.Destroy(boundary.gameObject);
            yield return null;
            checks.Add("All 4 monster prefabs use CTransform + kinematic Rigidbody2D; actual speeds and attack-boundary stopping verified.");
            var normal=Spawn("Normal",new Vector2(3,0));var heavy=Spawn("Heavy",new Vector2(4,1));
            Check(heavy.MaxHP>normal.MaxHP&&heavy.MoveSpeed<normal.MoveSpeed,"Heavy must be tougher and slower.");
            Check(turret.FindNearest()==normal,"Turret must choose nearest target.");
            var bulletPrefab=AssetDatabase.LoadAssetAtPath<TurretBullet>(SpartaPlanet.Editor.CurrencySetup.PrefabPath("TurretBullet"));
            var bullet=turret.GetComponent<CClone>().Create(bulletPrefab,turret.transform.position,Quaternion.identity);
            bullet.Launch(normal,10,10,station);
            Check(normal.CurrentHP==30,"Damage must not be applied before bullet arrives.");
            float end=Time.time+1;while(bullet&&Time.time<end)yield return null;
            Check(normal.CurrentHP==20&&heavy.CurrentHP==100,"Bullet must damage exactly one target by 10.");
            checks.Add("Bullet flight applies no instant damage, then damages only the selected target (30 -> 20); nearby heavy remains 100 HP.");
            checks.Add("Nearest target selection and heavy HP/speed differences passed.");
            Clear();yield return null;
            normal=Spawn("Normal",new Vector2(4,0));int beforeShots=turret.ShotsFired;turret.enabled=true;
            end=Time.time+4;while(normal&&Time.time<end)yield return null;
            Check(!normal,"Normal survives turret fire unexpectedly.");Check(turret.ShotsFired-beforeShots==3,"Normal should die from three 10-damage shots.");
            turret.enabled=false;checks.Add("Actual turret killed a normal monster with 3 projectile shots.");
            Clear();yield return null;
            heavy=Spawn("Heavy",new Vector2(4,1));for(int i=0;i<9;i++)heavy.TakeDamage(10);
            Check(heavy.CurrentHP==10&&!heavy.IsDead,"Heavy must survive 9 hits.");heavy.TakeDamage(10);Check(heavy.IsDead,"Heavy must die on the 10th hit.");yield return null;
            checks.Add("Heavy HP 100: survives 9 hits and dies on hit 10.");
            var split=Spawn("Splitter",new Vector2(4,0));split.TakeDamage(40);split.TakeDamage(40);yield return null;
            var fragments=Monster.Active.Where(m=>m&&m.IsFragment).ToArray();
            Check(fragments.Length==2&&Monster.Active.Count==2,"Splitter must create exactly 2 fragments once.");
            Check(fragments.All(m=>m.MaxHP==15&&m.TargetBase==station&&m.GetComponent<CClone>()),"Fragments must inherit target and use 15 HP.");
            foreach(var m in fragments)m.TakeDamage(999);yield return null;Check(Monster.Active.Count==0,"Fragments must not split recursively.");
            checks.Add("Splitter dies once -> exactly two smaller 15-HP monsters; fragment deaths do not split again.");
            normal=Spawn("Normal",new Vector2(1.45f,0));int hp=station.CurrentHP;
            end=Time.time+.6f;while(Time.time<end)yield return null;Check(station.CurrentHP==hp,"Attack happened before 1 second.");
            end=Time.time+.5f;while(Time.time<end)yield return null;Check(station.CurrentHP==hp-5,"First base attack must deal 5.");
            end=Time.time+1;while(Time.time<end)yield return null;Check(station.CurrentHP==hp-10,"Second base attack must deal 5.");
            Clear();yield return null;checks.Add("Monster reaches Base and attacks every second for 5 damage; it does not expire after arrival.");
            // A small staged gallery makes the three silhouettes and an in-flight bullet visible.
            Spawn("Normal",new Vector2(3,0));Spawn("Heavy",new Vector2(4,2));Spawn("Splitter",new Vector2(5,0));
            turret.enabled=true;end=Time.time+.12f;while(Time.time<end)yield return null;
            Capture();turret.enabled=false;Clear();yield return null;
            float start=Time.time;beacon.Spawned+=m=>{spawnTimes.Add(Time.time-start);spawnKinds.Add(m.Kind.ToString());};
            beacon.enabled=true;turret.enabled=true;end=Time.time+16f;
            while(spawnTimes.Count<3&&Time.time<end)yield return null;
            Check(spawnTimes.Count==3,"Beacon should spawn 3 monsters within 16 seconds.");
            Check(Mathf.Abs(spawnTimes[0]-5)<.2f&&Mathf.Abs(spawnTimes[1]-spawnTimes[0]-5)<.2f&&Mathf.Abs(spawnTimes[2]-spawnTimes[1]-5)<.2f,"Beacon 5-second interval failed.");
            Check(string.Join(",",spawnKinds)=="Normal,Heavy,Splitter","Beacon must cycle through 3 types.");
            checks.Add("Beacon spawns Normal, Heavy, Splitter in sequence every 5 seconds.");
            beacon.enabled=false;turret.enabled=false;Clear();yield return null;
            normal=Spawn("Normal",new Vector2(4,0));station.TakeDamage(10000);Vector3 pos=normal.transform.position;
            Check(beacon.SpawnNext()==null,"Destroyed Base must stop beacon.");turret.enabled=true;int shots=turret.ShotsFired;
            end=Time.time+.6f;while(Time.time<end)yield return null;
            Check(normal.transform.position==pos&&turret.ShotsFired==shots,"Destroyed Base must stop monster and turret.");
            checks.Add("Destroyed Base stops spawning, monster movement, and turret attacks.");
        }
        private void Capture()
        {
            var camera=Camera.main;Check(camera,"Main camera missing.");var old=camera.targetTexture;var active=RenderTexture.active;
            var rt=new RenderTexture(1280,720,24);var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();File.WriteAllBytes(DefenseSetup.Output+"/combat-playmode.png",image.EncodeToPNG());}
            finally{camera.targetTexture=old;RenderTexture.active=active;UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(image);}
        }
        private void Finish(bool passed,string message)
        {
            if(finished)return;finished=true;EditorApplication.update-=Tick;Application.runInBackground=previousBackground;
            Directory.CreateDirectory(DefenseSetup.Output);File.WriteAllText(DefenseSetup.Output+"/verification.json",JsonUtility.ToJson(new Result{passed=passed,message=message,checks=checks.ToArray(),spawnTimes=spawnTimes.ToArray(),spawnKinds=spawnKinds.ToArray()},true));
            Debug.Log("Sparta Defense: "+message);EditorApplication.isPlaying=false;
        }
        [Serializable]private class Result{public bool passed;public string message;public string[]checks;public float[]spawnTimes;public string[]spawnKinds;}
    }
}

