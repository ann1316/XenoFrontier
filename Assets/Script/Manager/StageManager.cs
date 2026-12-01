using System;
using System.Collections;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEngine;

namespace SpartaPlanet.World
{
    [DisallowMultipleComponent]
    public sealed class StageManager : MonoBehaviour
    {
        [SerializeField] private MapManager map;
        [SerializeField] private DefenseBase station;
        [SerializeField] private BaseTurret starterTurret;
        [SerializeField] private TurretConstructionManager construction;
        [SerializeField] private CurrencyManager wallet;
        [SerializeField] private TurretInventoryManager inventory;
        [SerializeField] private ResourceCollector collector;
        [SerializeField] private CameraController cameraControl;
        [SerializeField] private ArsenalHUD arsenalHUD;
        [SerializeField] private bool randomizeSeedOnStart=true;
        [SerializeField] private int initialSeed=12345;
        public int CurrentStage {get;private set;}
        public int CurrentSeed {get;private set;}
        public bool IsTransitioning {get;private set;}
        public string LastError {get;private set;}="";
        public event Action Changed;
        public MapManager Map=>map;
        public bool Ready=>CurrentStage>0 && !IsTransitioning;
        private int sessionSeed;
        private int transitionFrame=-1;
        private void Start()
        {
            if(SaveManager.Instance){SaveManager.Instance.StartSession();return;}
            sessionSeed=randomizeSeedOnStart?Guid.NewGuid().GetHashCode():initialSeed;
            BeginStage(1);
        }
        public void StartNewRun(Action afterMapCreated=null)
        {
            sessionSeed=randomizeSeedOnStart?Guid.NewGuid().GetHashCode():initialSeed;
            BeginStage(1,afterMapCreated);
        }
        public void RestoreRun(int stage,int seed,Action afterMapCreated)
        {
            sessionSeed=unchecked(seed-stage*104729);
            BeginStage(stage,afterMapCreated);
        }
        public void NextStage()
        {
            if(IsTransitioning || Time.frameCount==transitionFrame)return;
            if(SaveManager.Instance)SaveManager.Instance.SaveNow();
            BeginStage(CurrentStage+1);
        }
        private void BeginStage(int next,Action afterMapCreated=null)
        {
            if(!map || !station || !starterTurret || !construction || !wallet || !inventory || !collector || !cameraControl)
            {LastError="Stage references are incomplete.";Debug.LogError(LastError,this);Changed?.Invoke();return;}
            // Prepare and validate BEFORE removing anything from the current run.
            MapLayout layout;
            int seed=unchecked(sessionSeed+next*104729);
            try{layout=map.Prepare(next,seed);}catch(Exception e){LastError=e.Message;Debug.LogException(e,this);Changed?.Invoke();return;}
            transitionFrame=Time.frameCount;IsTransitioning=true;Changed?.Invoke();
            construction.SetTransitionLocked(true);construction.Cancel();collector.enabled=false;
            foreach(var beacon in FindObjectsByType<MonsterBeacon>())beacon.enabled=false;
            foreach(var monster in FindObjectsByType<Monster>())CPooledObject.Release(monster.gameObject);
            foreach(var bullet in FindObjectsByType<TurretBullet>())CPooledObject.Release(bullet.gameObject);
            foreach(var pickup in FindObjectsByType<WeaponPickup>(FindObjectsInactive.Include))Remove(pickup.gameObject);
            foreach(var turret in FindObjectsByType<BaseTurret>(FindObjectsInactive.Include))if(turret!=starterTurret)Remove(turret.gameObject);
            starterTurret.ResetForStage();station.RestoreHealth();inventory.ResetForStage();wallet.ResetForStage();collector.ResetForStage();
            map.Apply(layout);CurrentStage=next;CurrentSeed=seed;LastError="";
            cameraControl.ResetForMap(map.MapBounds);
            afterMapCreated?.Invoke();
            if(arsenalHUD)arsenalHUD.ResetForStage();
            StartCoroutine(FinishTransition());
        }
        private IEnumerator FinishTransition()
        {
            // Destroy is deferred: keep input and production locked until old instances are gone.
            yield return null;
            collector.enabled=true;IsTransitioning=false;construction.SetTransitionLocked(false);Changed?.Invoke();
        }
        private static void Remove(GameObject target){target.SetActive(false);Destroy(target);}
    }
}
