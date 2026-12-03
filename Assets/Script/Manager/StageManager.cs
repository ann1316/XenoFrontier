using System;
using System.Collections;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEngine;

namespace SpartaPlanet.World
{
    [DefaultExecutionOrder(-90), DisallowMultipleComponent]
    public sealed class StageManager : MonoBehaviour
    {
        public static StageManager Instance
        {
            get; private set;
        }
        [Header("Scene references")]
        [SerializeField] private MapManager map;
        [SerializeField] private DefenseBase station;
        [SerializeField] private BaseTurret starterTurret;
        [SerializeField] private TurretConstructionManager construction;
        [SerializeField] private CurrencyManager wallet;
        [SerializeField] private TurretInventoryManager inventory;
        [SerializeField] private ResourceCollector collector;
        [SerializeField] private CameraController cameraControl;
        [SerializeField] private ArsenalHUD arsenalHUD;
        [Header("Planet generation")]
        [SerializeField] private bool randomizeSeedOnStart = true;
        [SerializeField] private int initialSeed = 12345;
        [Header("Stage growth")]
        [SerializeField, Min(1)] private int firstLevelPoints = 100;
        [SerializeField, Min(0)] private int additionalPointsPerLevel = 50;
        [SerializeField, Range(2, 10000)] private int maximumLevel = 1000;
        [SerializeField, Min(0)] private int mutationPointsPerLevel = 1;
        [Header("Multipliers per stage level above 1")]
        [SerializeField, Min(0)] private float miningGrowth = .15f;
        [SerializeField, Min(0)] private float monsterHealthGrowth = .18f;
        [SerializeField, Min(0)] private float monsterDamageGrowth = .10f;
        [SerializeField, Min(0)] private float monsterSpeedGrowth = .02f;
        [SerializeField, Min(0)] private float spawnRateGrowth = .08f;

        private int sessionSeed;
        private int transitionFrame = -1;
        public event Action Changed;
        public int CurrentPlanet
        {
            get; private set;
        }
        public int CurrentStage => CurrentPlanet; // Serialized v1 saves and existing Editor callers use this as planet index.
        public int StageLevel { get; private set; } = 1;
        public long StagePoints
        {
            get; private set;
        }
        public int CurrentSeed
        {
            get; private set;
        }
        public bool IsTransitioning
        {
            get; private set;
        }
        public string LastError { get; private set; } = "";
        public MapManager Map => map;
        public bool Ready => CurrentPlanet > 0 && !IsTransitioning;
        public long RequiredStagePoints => StageGrowthRules.RequiredPoints(firstLevelPoints, additionalPointsPerLevel, StageLevel);
        public int MutationReward => (int)Math.Min(int.MaxValue, (long)Mathf.Max(0, StageLevel - 1) * Mathf.Max(0, mutationPointsPerLevel));
        public float MiningMultiplier => (float)StageGrowthRules.Multiplier(miningGrowth, StageLevel);
        public float SpawnRateMultiplier => (float)StageGrowthRules.Multiplier(spawnRateGrowth, StageLevel);
        public StageGrowthRules CaptureGrowthRules() => new StageGrowthRules
        {
            firstLevelPoints = firstLevelPoints,
            additionalPointsPerLevel = additionalPointsPerLevel,
            maximumLevel = maximumLevel,
            miningGrowth = miningGrowth,
            spawnRateGrowth = spawnRateGrowth
        };
        public float HealthMultiplier(int level) => 1f + monsterHealthGrowth * Mathf.Max(0, level - 1);
        public float DamageMultiplier(int level) => 1f + monsterDamageGrowth * Mathf.Max(0, level - 1);
        public float SpeedMultiplier(int level) => 1f + monsterSpeedGrowth * Mathf.Max(0, level - 1);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;
        private void Awake() => Instance = this;
        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            if (GameFlowManager.Instance && !GameFlowManager.Instance.IsBypassed)
                return;
            if (SaveManager.Instance)
                SaveManager.Instance.StartSession();
            else
                StartNewRun();
        }

        public void StartNewRun(Action afterMapCreated = null)
        {
            sessionSeed = randomizeSeedOnStart ? Guid.NewGuid().GetHashCode() : initialSeed;
            BeginPlanet(1, afterMapCreated);
        }

        public void RestoreRun(int planet, int seed, Action afterMapCreated, int level = 1, long points = 0)
        {
            sessionSeed = unchecked(seed - planet * 104729);
            BeginPlanet(planet, afterMapCreated, level, points);
        }

        public void NextStage() => NextPlanet();
        public void NextPlanet()
        {
            if (GameFlowManager.Instance && !GameFlowManager.Instance.IsBypassed)
            {
                GameFlowManager.Instance.Travel();
                return;
            }
            CommitNextPlanet();
        }

        public void CommitNextPlanet()
        {
            if (!Ready || Time.frameCount == transitionFrame)
                return;
            if (SaveManager.Instance)
                SaveManager.Instance.SaveNow();
            BeginPlanet(CurrentPlanet + 1, mutationReward: MutationReward);
        }

        public void AddStagePoints(long amount)
        {
            if (amount <= 0 || !Ready || !station || station.IsDestroyed || StageLevel >= maximumLevel)
                return;
            StagePoints += Math.Min(amount, long.MaxValue - StagePoints);
            int previousLevel = StageLevel;
            while (StageLevel < maximumLevel && StagePoints >= RequiredStagePoints)
            {
                StagePoints -= RequiredStagePoints;
                StageLevel++;
            }
            if (StageLevel >= maximumLevel)
                StagePoints = 0;
            if (previousLevel != StageLevel)
                ApplyCurrentDifficulty();
            Changed?.Invoke();
            if (SaveManager.Instance)
                SaveManager.Instance.RequestSave();
        }

        private void ApplyCurrentDifficulty()
        {
            foreach (var monster in Monster.Active)
                if (monster && !monster.IsDead)
                    monster.ApplyStageLevel(StageLevel);
            foreach (var beacon in map.Beacons)
                beacon.ApplyStageLevel(StageLevel, map.Beacons.Count);
        }

        private void BeginPlanet(int next, Action afterMapCreated = null, int level = 1, long points = 0, int mutationReward = 0)
        {
            if (!map || !station || !starterTurret || !construction || !wallet || !inventory || !collector || !cameraControl)
            {
                LastError = "Stage references are incomplete.";
                Changed?.Invoke();
                return;
            }

            int seed = unchecked(sessionSeed + next * 104729);
            MapLayout layout;
            try
            {
                layout = map.Prepare(next, seed);
            }
            catch (Exception exception)
            {
                LastError = exception.Message;
                Changed?.Invoke();
                return;
            }

            // Validate the destination before granting a travel reward or clearing the current run.
            transitionFrame = Time.frameCount;
            IsTransitioning = true;
            if (mutationReward > 0 && !wallet.TryAdd(CurrencyType.MutationPoints, mutationReward))
            {
                IsTransitioning = false;
                LastError = "Mutation wallet is full. Spend points before travelling.";
                Changed?.Invoke();
                return;
            }
            Changed?.Invoke();
            construction.SetTransitionLocked(true);
            construction.Cancel();
            ClearCombatObjects();
            ResetRunState();

            StageLevel = Mathf.Clamp(level, 1, maximumLevel);
            StagePoints = Math.Max(0, Math.Min(points, RequiredStagePoints - 1));
            map.Apply(layout);
            CurrentPlanet = next;
            CurrentSeed = seed;
            LastError = "";
            cameraControl.ResetForMap(map.MapBounds);
            afterMapCreated?.Invoke();
            if (arsenalHUD)
                arsenalHUD.ResetForStage();
            StartCoroutine(FinishTransition());
        }

        private void ClearCombatObjects()
        {
            collector.enabled = false;
            foreach (var beacon in FindObjectsByType<MonsterBeacon>())
                beacon.enabled = false;
            foreach (var monster in FindObjectsByType<Monster>())
                CPooledObject.Release(monster.gameObject);
            foreach (var bullet in FindObjectsByType<TurretBullet>())
                CPooledObject.Release(bullet.gameObject);
            foreach (var effect in FindObjectsByType<CImpactEffect>())
                CPooledObject.Release(effect.gameObject);
            foreach (var pickup in FindObjectsByType<WeaponPickup>(FindObjectsInactive.Include))
                Remove(pickup.gameObject);
            foreach (var turret in FindObjectsByType<BaseTurret>(FindObjectsInactive.Include))
                if (turret != starterTurret)
                    Remove(turret.gameObject);
        }

        private void ResetRunState()
        {
            if (SaveManager.Instance)
                SaveManager.Instance.ResetOfflineRemainder();
            if (RunUpgradeManager.Instance)
                RunUpgradeManager.Instance.ResetAll();
            starterTurret.ResetForStage();
            station.RestoreHealth();
            inventory.ResetForStage();
            wallet.ResetForStage();
            collector.ResetForStage();
        }

        private IEnumerator FinishTransition()
        {
            yield return null;
            collector.enabled = true;
            IsTransitioning = false;
            construction.SetTransitionLocked(false);
            Changed?.Invoke();
        }

        private static void Remove(GameObject target)
        {
            target.SetActive(false);
            Destroy(target);
        }
    }
}
