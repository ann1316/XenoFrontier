using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace SpartaPlanet.Editor
{
    public sealed class ArsenalVerification
    {
        private IEnumerator routine;
        private readonly List<string> checks=new List<string>();
        private bool previousBackground;
        private double started;
        private CClone cloning;
        private DefenseBase station;
        public static void Begin()
        {
            var test=new ArsenalVerification();test.previousBackground=Application.runInBackground;Application.runInBackground=true;
            test.started=EditorApplication.timeSinceStartup;test.routine=test.Run();EditorApplication.update+=test.Tick;
        }
        private void Tick()
        {
            try{
                if(!EditorApplication.isPlaying)throw new Exception("Play Mode interrupted.");
                if(EditorApplication.timeSinceStartup-started>90)throw new Exception("Arsenal verification timeout.");
                if(!routine.MoveNext())Finish(true,"All arsenal checks passed.");
            }catch(Exception e){Finish(false,e.ToString());}
        }
        private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
        private static void Chance(Monster monster,float chance)
        {var s=new SerializedObject(monster.GetComponent<CWeaponDrop>());s.FindProperty("chance").floatValue=chance;s.ApplyModifiedPropertiesWithoutUndo();}
        private Monster Spawn(Vector2 position)
        {
            var monster=cloning.Create(AssetDatabase.LoadAssetAtPath<Monster>(ArsenalSetup.PrefabPath("Monster_Heavy")),position,Quaternion.identity);
            monster.Initialize(null);Chance(monster,0);return monster;
        }
        private TurretBullet Bullet(Monster target,int damage,TurretKind kind,float radius=1.5f,int poison=0)
        {
            var bullet=cloning.Create(AssetDatabase.LoadAssetAtPath<TurretBullet>(ArsenalSetup.PrefabPath("TurretBullet")),target.transform.position-Vector3.up*.1f,Quaternion.identity);
            bullet.Launch(target,damage,30,station);bullet.Configure(kind,radius,1.25f,3,1.2f,poison);return bullet;
        }
        private static void Clear()
        {foreach(var m in Monster.Active.ToArray())if(m)UnityEngine.Object.Destroy(m.gameObject);foreach(var b in UnityEngine.Object.FindObjectsByType<TurretBullet>())UnityEngine.Object.Destroy(b.gameObject);}
        private static Vector2 Free(TurretConstructionManager build,int index)
        {
            var area=GameObject.Find("Terrain").GetComponent<SpriteRenderer>().bounds;
            for(float y=area.min.y+1;y<area.max.y-1;y+=.5f)
                for(float x=area.min.x+1;x<area.max.x-1;x+=.5f)
                {var p=new Vector2(Mathf.Round(x*2)/2,Mathf.Round(y*2)/2);if(build.CanPlace(index,p,out _))return p;}
            throw new Exception("No free build position.");
        }
        private IEnumerator Run()
        {
            var build=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();var inventory=WeaponInventoryManager.Instance;var wallet=CurrencyManager.Instance;
            station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();Check(build && inventory && wallet && station,"Missing scene managers.");
            cloning=build.GetComponent<CClone>();
            foreach(var beacon in UnityEngine.Object.FindObjectsByType<MonsterBeacon>())beacon.enabled=false;
            foreach(var t in UnityEngine.Object.FindObjectsByType<BaseTurret>())t.enabled=false;
            foreach(var collector in UnityEngine.Object.FindObjectsByType<ResourceCollector>())collector.enabled=false;
            Clear();yield return null;
            var compactHUD=UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>();
            var compactPanel=compactHUD.transform.Find("ArsenalPanel");
            var buildPanel=compactHUD.transform.Find("BuildPanel");
            build.Cancel();
            Check(!compactPanel.gameObject.activeSelf && !buildPanel.gameObject.activeSelf,"Panels should start closed.");
            var toggle=compactHUD.transform.Find("BuildToggle").GetComponent<Button>();
            toggle.onClick.Invoke();Check(buildPanel.gameObject.activeSelf,"Build toggle did not open.");
            toggle.onClick.Invoke();Check(!buildPanel.gameObject.activeSelf,"Build toggle did not close.");
            int startBalance=wallet.GetBalance(CurrencyType.Iron);
            if(startBalance>0)wallet.TrySpend(CurrencyType.Iron,startBalance);
            Check(!build.TryBuild(0,Free(build,0),out _),"Construction without resources succeeded.");
            wallet.TryAdd(CurrencyType.Iron,500);int balance=wallet.GetBalance(CurrencyType.Iron);
            Check(!build.TryBuild(0,station.transform.position,out _) && wallet.GetBalance(CurrencyType.Iron)==balance,"Blocked placement charged resources.");
            Check(!build.TryBuild(0,new Vector2(10000,10000),out _),"Out of bounds placement succeeded.");
            var turrets=new BaseTurret[3];
            for(int i=0;i<3;i++){
                Vector2 p=Free(build,i);int before=wallet.GetBalance(CurrencyType.Iron);
                Check(build.TryBuild(i,p,out turrets[i]),"Could not build turret type "+i);turrets[i].enabled=false;
                Check(before-wallet.GetBalance(CurrencyType.Iron)==build.Plan(i).cost,"Incorrect build charge.");
                Check(!build.TryBuild(i,p,out _) && wallet.GetBalance(CurrencyType.Iron)==before-build.Plan(i).cost,"Overlapping turret was built or charged.");
                Check(turrets[i].Kind==(TurretKind)i && turrets[i].GetComponent<CWeaponSlot>(),"Wrong prefab or missing slots.");
            }
            checks.Add("All 3 unlocked types build with exact cost; insufficient funds, overlap, occupied base and out-of-bounds builds are rejected without charging.");
                        build.Select(turrets[0]);
            Check(compactPanel.gameObject.activeSelf,"Selected turret panel missing.");
            int fundsBeforeUpgrade=wallet.GetBalance(CurrencyType.Iron),upgradeCost=turrets[0].UpgradeCost;
            int beforeDamage=turrets[0].Damage;
            compactPanel.Find("Upgrade").GetComponent<Button>().onClick.Invoke();
            Check(turrets[0].Level==2 && turrets[0].Damage==beforeDamage*2 && wallet.GetBalance(CurrencyType.Iron)==fundsBeforeUpgrade-upgradeCost,"Upgrade stats or charge incorrect.");
            int rest=wallet.GetBalance(CurrencyType.Iron);wallet.TrySpend(CurrencyType.Iron,rest);
            Check(!turrets[0].TryUpgrade(wallet) && turrets[0].Level==2,"Unaffordable upgrade succeeded.");
            wallet.TryAdd(CurrencyType.Iron,rest);turrets[0].SetLevel(turrets[0].MaximumLevel);
            Check(!turrets[0].TryUpgrade(wallet) && wallet.GetBalance(CurrencyType.Iron)==rest,"Max upgrade charged resources.");
            turrets[0].SetLevel(1);build.Select(turrets[0]);
            inventory.Add(WeaponKind.RapidFire,1);
            compactPanel.Find("Slot2").GetComponent<Button>().onClick.Invoke();
            compactPanel.Find("Equip").GetComponent<Button>().onClick.Invoke();
            Check(turrets[0].Equipment.Get(2).equipped && compactPanel.Find("Slot2").GetComponentInChildren<Text>().text.Contains("Rapid Fire"),"Slot equip UI not synchronized.");
            compactPanel.Find("Unequip").GetComponent<Button>().onClick.Invoke();
            Check(!turrets[0].Equipment.Get(2).equipped,"Slot unequip UI failed.");
            // Consume the extra verification weapon without affecting later inventory assertions.
            inventory.TryEquip(turrets[2].Equipment,0,WeaponKind.RapidFire,1);
            compactPanel.Find("Close").GetComponent<Button>().onClick.Invoke();
            Check(!build.Selected && !compactPanel.gameObject.activeSelf,"Close must clear selection.");
            build.Select(turrets[0]);
            checks.Add("Compact toggle; selection opens detail; close clears selection; paid upgrade, insufficient funds and max-level guards; three-slot equip/unequip display.");
            var slots=turrets[0].Equipment;
            for(int i=0;i<3;i++)inventory.Add(WeaponKind.RapidFire,1);
            for(int i=0;i<3;i++)Check(inventory.TryEquip(slots,i,WeaponKind.RapidFire,1),"Duplicate weapon cannot be equipped in slot "+i);
            Check(inventory.Count(WeaponKind.RapidFire,1)==0 && Mathf.Abs(slots.FireRateMultiplier-1.75f)<.001f,"Three same weapons must add their bonuses.");
            Check(Mathf.Abs(turrets[0].EffectiveInterval-.5f/1.75f)<.001f,"Fire-rate interval mismatch.");
            Check(!inventory.TryMerge(WeaponKind.RapidFire,1),"Equipped items were consumed by merge.");
            for(int i=0;i<3;i++)Check(inventory.TryUnequip(slots,i),"Unequip failed.");
            Check(inventory.Count(WeaponKind.RapidFire,1)==3 && inventory.Count(WeaponKind.RapidFire,2)==0,"Weapons auto-merged or ownership lost.");
            var hud=UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>();
            var panel=hud.transform.Find("ArsenalPanel");
            yield return null; // Let the anchored detail panel follow its selected turret before raycast checks.
            Canvas.ForceUpdateCanvases();
            var hits=new List<RaycastResult>();
            foreach(var ui in new[]{panel, UnityEngine.Object.FindAnyObjectByType<CurrencyHUD>().transform.Find("ResourcePanel")})
            {
                var rect=(RectTransform)ui;
                var screen=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
                hits.Clear();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=screen},hits);
                Check(hits.Count>0,"HUD panel does not block world placement clicks.");
            }
            checks.Add("Both HUD panels block pointer clicks from passing through to ground placement.");
            panel.Find("Merge").GetComponent<Button>().onClick.Invoke();
            Check(inventory.Count(WeaponKind.RapidFire,1)==0 && inventory.Count(WeaponKind.RapidFire,2)==1,"Manual merge UI failed.");
            Check(!inventory.TryMerge(WeaponKind.RapidFire,2) && !inventory.TryMerge(WeaponKind.RapidFire,5),"Invalid merge accepted.");
            Check(inventory.TryEquip(slots,0,WeaponKind.RapidFire,2),"G2 equip failed.");
            inventory.Add(WeaponKind.Venom,1);Check(inventory.TryEquip(slots,0,WeaponKind.Venom,1) && inventory.Count(WeaponKind.RapidFire,2)==1,"Replace lost previous weapon.");
            inventory.Add(WeaponKind.BlastLens,2);Check(!inventory.TryEquip(slots,1,WeaponKind.BlastLens,2),"Incompatible weapon accepted.");
            Check(inventory.TryEquip(turrets[1].Equipment,0,WeaponKind.BlastLens,2) && Mathf.Abs(turrets[1].EffectiveBlastRadius-2.25f)<.001f,"Blast bonus incorrect.");
            inventory.Add(WeaponKind.Venom,2);Check(inventory.TryEquip(slots,1,WeaponKind.Venom,2) && slots.PoisonDamage==6,"Poison weapon bonuses not added.");
            checks.Add("Three duplicate-compatible slots; additive bonuses; swap/unequip preserve ownership; manual 3-to-1 merge excludes equipped items; grade cap and compatibility enforced.");
            var a=Spawn(Vector2.zero);var b=Spawn(Vector2.right);var c=Spawn(Vector2.right*3);
            Bullet(a,10,TurretKind.Basic);float end=Time.time+.25f;while(Time.time<end)yield return null;
            Check(a.CurrentHP==90 && b.CurrentHP==100 && c.CurrentHP==100,"Basic turret hit more than one target.");
            Clear();yield return null;
            a=Spawn(Vector2.zero);b=Spawn(Vector2.right*2);c=Spawn(Vector2.right*3);
            Bullet(a,15,TurretKind.Explosive,turrets[1].EffectiveBlastRadius);end=Time.time+.25f;while(Time.time<end)yield return null;
            Check(a.CurrentHP==85 && b.CurrentHP==85 && c.CurrentHP==100,"Explosion radius or damage incorrect.");
            Clear();yield return null;
            a=Spawn(Vector2.zero);b=Spawn(Vector2.right);c=Spawn(Vector2.right*2);var d=Spawn(Vector2.right*3);
            Bullet(a,10,TurretKind.Chain);end=Time.time+.6f;while(Time.time<end)yield return null;
            Check(a.CurrentHP==90 && b.CurrentHP==88 && c.CurrentHP==85 && d.CurrentHP==100,"Chain repeats targets, exceeds limit or uses wrong increasing damage.");
            Clear();yield return null;
            a=Spawn(Vector2.zero);Bullet(a,10,TurretKind.Basic,1.5f,4);
            end=Time.time+3.3f;while(Time.time<end)yield return null;
            Check(a.CurrentHP==78 && !a.GetComponent<CDamageOverTime>().IsPoisoned,"Poison did not deal exactly 3 ticks then expire.");
            checks.Add("Actual projectiles: single hit only; expanded splash hits inside/outside boundary correctly; chain hits 3 unique targets for 10/12/15; poison deals 3 timed ticks.");
            Clear();yield return null;
            a=Spawn(Vector2.zero);Chance(a,1);
            int beforeDrops=Enumerable.Range(0,3).Sum(i=>inventory.Count((WeaponKind)i,1));
            a.TakeDamage(999);a.TakeDamage(999);yield return null;
            Check(UnityEngine.Object.FindObjectsByType<WeaponPickup>().Length==1,"Repeated lethal damage created duplicate pickups.");
            end=Time.time+1;while(Time.time<end)yield return null;
            Check(Enumerable.Range(0,3).Sum(i=>inventory.Count((WeaponKind)i,1))==beforeDrops+1,"Drop failed to auto-collect.");
            a=Spawn(Vector2.zero);Chance(a,0);a.TakeDamage(999);yield return null;
            Check(UnityEngine.Object.FindObjectsByType<WeaponPickup>().Length==0,"Zero chance created a pickup.");
            a=Spawn(Vector2.zero);Chance(a,1);UnityEngine.Object.Destroy(a.gameObject);yield return null;
            Check(UnityEngine.Object.FindObjectsByType<WeaponPickup>().Length==0,"Cleanup created a drop.");
            checks.Add("0% and 100% drop boundaries, one pickup per death, auto-collection, and no drops on cleanup.");
            build.Select(turrets[0]);
            foreach(var t in UnityEngine.Object.FindObjectsByType<BaseTurret>())t.enabled=true;
            foreach(var beacon in UnityEngine.Object.FindObjectsByType<MonsterBeacon>())beacon.enabled=true;
            foreach(var collector in UnityEngine.Object.FindObjectsByType<ResourceCollector>())collector.enabled=true;
            end=Time.time+6;while(Time.time<end)yield return null;
            Canvas.ForceUpdateCanvases();ScreenCapture.CaptureScreenshot(ArsenalSetup.Output+"/arsenal-playmode.png");
            end=Time.time+1;while(Time.time<end)yield return null;
            station.TakeDamage(10000);int funds=wallet.GetBalance(CurrencyType.Iron);
            Check(!build.TryBuild(0,Vector2.zero,out _) && wallet.GetBalance(CurrencyType.Iron)==funds,"Destroyed base permits building.");
            checks.Add("Construction and equipment HUD connected; destroyed base blocks new construction.");
        }
        private void Finish(bool passed,string message)
        {
            EditorApplication.update-=Tick;Application.runInBackground=previousBackground;
            File.WriteAllText(ArsenalSetup.Output+"/verification.json",JsonUtility.ToJson(new Result{passed=passed,message=message,checks=checks.ToArray()},true));
            Debug.Log("Arsenal verification: "+message);EditorApplication.isPlaying=false;
        }
        [Serializable]private class Result{public bool passed;public string message;public string[] checks;}
    }
}
