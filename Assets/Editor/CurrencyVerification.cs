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

namespace SpartaPlanet.Editor
{
    public sealed class CurrencyVerification
    {
        private IEnumerator routine;
        private readonly List<string> checks=new List<string>();
        private bool previousBackground;
        private double start;
        public static void Begin()
        {
            var test=new CurrencyVerification(); test.previousBackground=Application.runInBackground;
            Application.runInBackground=true; test.start=EditorApplication.timeSinceStartup;
            test.routine=test.Run(); EditorApplication.update+=test.Tick;
        }
        private static void Check(bool ok,string message) { if(!ok)throw new Exception(message); }
        private void Tick()
        {
            try {
                if(!EditorApplication.isPlaying)throw new Exception("Play Mode interrupted.");
                if(EditorApplication.timeSinceStartup-start>60)throw new Exception("Verification timeout.");
                if(!routine.MoveNext())Finish(true,"All currency checks passed.");
            }catch(Exception e){Finish(false,e.ToString());}
        }
        private IEnumerator Run()
        {
            var wallet=CurrencyManager.Instance;
            var collector=UnityEngine.Object.FindAnyObjectByType<ResourceCollector>();
            var hud=UnityEngine.Object.FindAnyObjectByType<CurrencyHUD>();
            var beacon=UnityEngine.Object.FindAnyObjectByType<MonsterBeacon>();
            var turret=UnityEngine.Object.FindAnyObjectByType<BaseTurret>();
            var station=UnityEngine.Object.FindAnyObjectByType<DefenseBase>();
            Check(wallet && collector && hud && beacon && turret && station,"Scene connections missing.");
            collector.enabled=false; beacon.enabled=false; turret.enabled=false;
            Check(UnityEngine.Object.FindObjectsByType<CurrencyManager>().Length==1 && UnityEngine.Object.FindObjectsByType<ResourceCollector>().Length==1,"One wallet and collector required.");
            int notices=0; wallet.Changed+=_=>notices++;
            foreach(CurrencyType type in Enum.GetValues(typeof(CurrencyType)))
            {
                int initial=wallet.GetBalance(type); long total=wallet.GetTotalEarned(type);
                Check(wallet.TryAdd(type,12) && wallet.GetBalance(type)==initial+12,"Add failed: "+type);
                Check(wallet.TrySpend(type,5) && wallet.GetBalance(type)==initial+7,"Spend failed: "+type);
                Check(wallet.GetTotalEarned(type)==total+12,"Spending reduced earned total.");
                Check(!wallet.TrySpend(type,int.MaxValue) && !wallet.TrySpend(type,-1) && !wallet.TryAdd(type,0) && !wallet.TryAdd(type,-2),"Invalid transaction accepted.");
            }
            Check(notices==10,"Invalid transaction emitted an event.");
            Check(!wallet.TryAdd(CurrencyType.Iron,int.MaxValue),"Overflow accepted.");
            Check(!wallet.TryAdd((CurrencyType)999,1),"Unknown currency accepted.");
            Check(hud.transform.Find("ResourcePanel/Amount0").GetComponent<Text>().text==wallet.GetBalance(CurrencyType.Iron).ToString("N0"),"HUD not updated synchronously.");
            hud.enabled=false; wallet.TryAdd(CurrencyType.Iron,1); hud.enabled=true;
            Check(hud.transform.Find("ResourcePanel/Amount0").GetComponent<Text>().text==wallet.GetBalance(CurrencyType.Iron).ToString("N0"),"HUD re-enable failed.");
            checks.Add("All five currencies: add/spend, insufficient funds, negative/zero/overflow rejection, cumulative earnings, events, HUD update and re-enable.");
            var clone=beacon.GetComponent<CClone>();
            foreach(string kind in new[]{"Normal","Heavy","Splitter"})
            {
                var prefab=AssetDatabase.LoadAssetAtPath<Monster>(CurrencySetup.MonsterPath(kind));
                var monster=clone.Create(prefab,station.transform.position+Vector3.right*3,Quaternion.identity);monster.Initialize(station);
                int before=wallet.GetBalance(CurrencyType.MutationPoints);
                monster.TakeDamage(monster.MaxHP-1);
                Check(wallet.GetBalance(CurrencyType.MutationPoints)==before,"Nonlethal damage paid a reward.");
                monster.TakeDamage(1); monster.TakeDamage(999);
                Check(wallet.GetBalance(CurrencyType.MutationPoints)==before+(kind=="Heavy"?4:1),"Death reward wrong or duplicated.");
                yield return null;
                if(kind=="Splitter") {
                    var children=Monster.Active.Where(x=>x && x.IsFragment).ToArray(); Check(children.Length==2,"Expected two fragments.");
                    foreach(var child in children){child.TakeDamage(999);child.TakeDamage(999);}
                    Check(wallet.GetBalance(CurrencyType.MutationPoints)==before+3,"Splitter family must pay exactly 3.");
                    yield return null;
                }
            }
            var cleanup=clone.Create(AssetDatabase.LoadAssetAtPath<Monster>(CurrencySetup.MonsterPath("Normal")),Vector3.zero,Quaternion.identity);
            int prior=wallet.GetBalance(CurrencyType.MutationPoints); UnityEngine.Object.Destroy(cleanup.gameObject); yield return null;
            Check(prior==wallet.GetBalance(CurrencyType.MutationPoints),"Despawn incorrectly pays a reward.");
            checks.Add("Normal=1, Heavy=4, Splitter parent + two fragments=3; repeated lethal damage and cleanup never duplicate rewards.");
            int iron=wallet.GetBalance(CurrencyType.Iron); collector.enabled=true;
            float end=Time.time+collector.Interval+.1f; while(Time.time<end)yield return null;
            Check(wallet.GetBalance(CurrencyType.Iron)==iron+5,"Collector cycle failed.");
            checks.Add("One collector produces 5 Iron per 3-second cycle through CReward.");
            beacon.enabled=true;turret.enabled=true;
            end=Time.time+7;while(Time.time<end)yield return null;
            Canvas.ForceUpdateCanvases(); ScreenCapture.CaptureScreenshot(OutputPath("currency-playmode.png"));
            end=Time.time+1;while(Time.time<end)yield return null;
            station.TakeDamage(10000); iron=wallet.GetBalance(CurrencyType.Iron);
            end=Time.time+collector.Interval+.1f;while(Time.time<end)yield return null;
            Check(wallet.GetBalance(CurrencyType.Iron)==iron,"Destroyed base did not stop production.");
            checks.Add("Base destruction stops mining; HUD and combat run together without replacing original scene objects.");
        }
        private static string OutputPath(string name)=>CurrencySetup.Output+"/"+name;
        private void Finish(bool passed,string message)
        {
            EditorApplication.update-=Tick; Application.runInBackground=previousBackground;
            File.WriteAllText(OutputPath("verification.json"),JsonUtility.ToJson(new Result{passed=passed,message=message,checks=checks.ToArray()},true));
            Debug.Log("Currency verification: "+message); EditorApplication.isPlaying=false;
        }
        [Serializable]private class Result { public bool passed;public string message;public string[] checks; }
    }
}
