using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using SpartaPlanet.World;
using UnityEngine;

/// <summary>One coherent progress snapshot; gameplay managers never write partial saves while this is active.</summary>
[DefaultExecutionOrder(-200), DisallowMultipleComponent, RequireComponent(typeof(CClone))]
public sealed class SaveManager : MonoBehaviour
{
    public static SaveManager Instance
    {
        get; private set;
    }
    [SerializeField] private StageManager stages;
    [SerializeField] private CurrencyManager wallet;
    [SerializeField] private PermanentUpgradeManager research;
    [SerializeField] private TurretInventoryManager inventory;
    [SerializeField] private TurretConstructionManager construction;
    [SerializeField] private DefenseBase station;
    [SerializeField] private BaseTurret starterTurret;
    [SerializeField] private ResourceCollector collector;
    [SerializeField] private CameraController cameraControl;
    [SerializeField] private OfflineProgressManager offline;
    private DateTime checkpointUtc = DateTime.MinValue;
    private double offlinePointRemainder;
    [Tooltip("Normal, Heavy, Splitter and Fragment prefabs. Creation uses CClone and the existing pool.")]
    [SerializeField] private Monster[] monsterPrefabs;
    [SerializeField, Min(1)] private float autoSaveInterval = 10;
    private bool ready, dirty, quitting, blocked, resetPending, preserveBackupOnce;
    private bool sessionSubscribed;
    private bool sessionStarted;
    private bool verificationSession;
    private float nextSave, dirtySince;
    public bool IsRestoring
    {
        get; private set;
    }
    public bool IsReady => ready && stages && stages.Ready && !IsRestoring;
    public string Status { get; private set; } = "Preparing save...";
    public string LastError { get; private set; } = "";
    public bool LoadedExisting
    {
        get; private set;
    }
    public bool RecoveredBackup
    {
        get; private set;
    }
    public bool SavingBlocked => blocked;
    public bool HasSavedProgress => TryRead(SavePath, out _) || TryRead(BackupPath, out _);
    public bool HasProgressData => File.Exists(SavePath) || File.Exists(BackupPath);
    public event Action Changed;
    public string SavePath => Path.Combine(Application.persistentDataPath, "SpartaPlanet.Progress.v1" + (Verification ? ".Verification" : "") + ".json");
    public string BackupPath => SavePath + ".bak";
    private string ResetPath => SavePath + ".reset";
    private bool Verification => verificationSession;
    private static bool VerificationRequested
    {
        get
        {
#if UNITY_EDITOR
            return UnityEditor.SessionState.GetBool("SpartaPlanet.Research.Test", false)
                || UnityEditor.SessionState.GetBool("SpartaPlanet.GameplayPolish.FlowTest", false);
#else
            return false;
#endif
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() => Instance = null;
    private void Awake()
    {
        // The save destination cannot switch when another Editor tool changes its flags.
        verificationSession = VerificationRequested;
#if UNITY_EDITOR
        // Existing feature tests intentionally start from their own isolated legacy fixture.
        if (Verification && !UnityEditor.SessionState.GetBool("SpartaPlanet.Save.Test", false)) { enabled=false;return; }
#endif
        if (Instance && Instance != this)
        {
            enabled = false;
            return;
        }
        Instance = this;
    }
    public void StartSession()
    {
        if (sessionStarted)
            return;
        if (!stages || !wallet || !research || !inventory || !construction || !station || !starterTurret || !collector || !cameraControl)
        {
            Fail("Save references are incomplete.");
            return;
        }
        SubscribeSession();
        IsRestoring = true;
        if (File.Exists(ResetPath))
        {
            BeginFresh(true);
            return;
        }
        bool exists = File.Exists(SavePath) || File.Exists(BackupPath);
        if (TryRead(SavePath, out Progress progress) || TryBackup(out progress))
        {
            LoadedExisting = true;
            try
            {
                bool settle = offline;
#if UNITY_EDITOR
                // Older feature suites deliberately require a frozen, exact restart fixture.
                settle &= !Verification || UnityEditor.SessionState.GetBool("SpartaPlanet.Offline.Test", false);
#endif
                if (settle)
                {
                    var settled = JsonUtility.FromJson<Progress>(JsonUtility.ToJson(progress));
                    var receipt = offline.Calculate(settled, DateTime.UtcNow);
                    settled.version = 4;
                    // Commit reward and checkpoint together before exposing either to gameplay.
                    WriteProgress(settled, true);
                    progress = settled;
                    offline.Publish(receipt);
                }
                if (DateTime.TryParse(progress.savedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime timestamp))
                    checkpointUtc = timestamp.ToUniversalTime();
                stages.RestoreRun(progress.stage, progress.seed, () => Restore(progress), Math.Max(1, progress.stageLevel), progress.stagePoints);
            }
            catch (Exception e)
            {
                blocked = true;
                Fail("Restore failed: " + e.Message);
                // Keep the source files intact, but leave a playable fresh map and an accessible reset button.
                try
                {
                    stages.StartNewRun();
                }
                catch (Exception) { IsRestoring = false; }
            }
        }
        else
        {
            if (exists)
            {
                blocked = true;
                Status = "Save unreadable. Choose NEW GAME to reset.";
            }
            // First migration preserves previously earned research and turrets; unreadable full saves are never replaced automatically.
            if (!exists)
            {
                research.LoadProgress();
                inventory.LoadProgress();
            }
            stages.StartNewRun();
        }
    }
    private void SubscribeSession()
    {
        sessionStarted = true;
        if (sessionSubscribed)
            return;
        sessionSubscribed = true;
        wallet.Changed += WalletChanged;
        inventory.Changed += RequestSave;
        research.Changed += RequestSave;
        stages.Changed += StageChanged;
    }
    private bool TryBackup(out Progress data)
    {
        bool recovered = TryRead(BackupPath, out data);
        if (recovered)
        {
            RecoveredBackup = true;
            preserveBackupOnce = true;
            Status = "Recovered previous autosave.";
        }
        return recovered;
    }
    private void StageChanged()
    {
        if (!stages.Ready)
            return;
        ready = true;
        IsRestoring = false;
        if (!blocked)
        {
            RequestSave();
            if (resetPending || !File.Exists(SavePath))
                SaveNow();
        }
        Changed?.Invoke();
    }
    private void WalletChanged(CurrencyType _) => RequestSave();
    public void RequestSave()
    {
        if (!IsReady || blocked || quitting)
            return;
        if (!dirty)
            dirtySince = Time.unscaledTime;
        dirty = true;
    }
    private void LateUpdate()
    {
        if (IsReady && !blocked && (Time.unscaledTime >= nextSave || (dirty && Time.unscaledTime - dirtySince >= 1f)))
            SaveNow();
    }
    private void OnApplicationPause(bool paused)
    {
        if (paused)
            SaveNow();
    }
    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            SaveNow();
    }
    private void OnApplicationQuit()
    {
        if (Instance == this)
        {
            SaveNow();
            quitting = true;
        }
    }
    private void OnDestroy()
    {
        if (wallet)
            wallet.Changed -= WalletChanged;
        if (inventory)
            inventory.Changed -= RequestSave;
        if (research)
            research.Changed -= RequestSave;
        if (stages)
            stages.Changed -= StageChanged;
        if (Instance == this)
            Instance = null;
    }

    public bool SaveNow()
    {
        if (Instance != this || !IsReady || blocked || quitting)
            return false;
        try
        {
            WriteProgress(Capture(), resetPending);
            if (resetPending)
            {
                inventory.DeleteLegacySave();
                research.DeleteLegacySave();
                PlayerPrefs.Save();
                File.Delete(ResetPath);
                resetPending = false;
            }
            preserveBackupOnce = false;
            dirty = false;
            nextSave = Time.unscaledTime + Mathf.Max(1, autoSaveInterval);
            LastError = "";
            Status = "Saved " + DateTime.Now.ToString("HH:mm:ss");
            Changed?.Invoke();
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
        {
            nextSave = Time.unscaledTime + 5;
            dirty = false;
            Fail("Save failed: " + e.Message);
            return false;
        }
    }

    private void WriteProgress(Progress progress, bool mirrorBackup)
    {
        string payload = JsonUtility.ToJson(progress);
        string json = JsonUtility.ToJson(new Envelope { payload = payload, checksum = Hash(payload) }, true);
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
        string temporary = SavePath + ".tmp";
        File.WriteAllText(temporary, json, Encoding.UTF8);
        if (File.Exists(SavePath))
            File.Replace(temporary, SavePath, preserveBackupOnce ? null : BackupPath);
        else
            File.Move(temporary, SavePath);
        // Never leave an unsettled backup that could award the same offline interval again.
        if (mirrorBackup || !File.Exists(BackupPath))
            File.Copy(SavePath, BackupPath, true);
    }

    public void ResetOfflineRemainder() => offlinePointRemainder = 0;

    private string CaptureTimestamp()
    {
        var now = DateTime.UtcNow;
        if (now > checkpointUtc)
            checkpointUtc = now;
        return checkpointUtc.ToString("O");
    }

    /// <summary>Called only after the dedicated new-game confirmation. Never deletes unrelated PlayerPrefs.</summary>
    public bool ResetAllProgress()
    {
        if (!stages || stages.IsTransitioning || IsRestoring || quitting)
            return false;
        try
        {
            // Validate map configuration before committing the reset intent.
            stages.Map.Prepare(1, 12345);
            SubscribeSession();
            Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
            File.WriteAllText(ResetPath, "Start a fresh game; ignore all previous progress.");
            BeginFresh(true);
            return true;
        }
        catch (Exception e) { Fail("New game failed: " + e.Message); return false; }
    }
    private void BeginFresh(bool reset)
    {
        IsRestoring = true;
        ready = false;
        blocked = false;
        resetPending = reset;
        LoadedExisting = false;
        construction.Cancel();
        checkpointUtc = DateTime.MinValue;
        if (offline)
            offline.ClearResult();
        starterTurret.SetGrade(1);
        research.ResetAll();
        inventory.ClearProgress();
        wallet.ResetAll();
        Status = "Starting a new game...";
        Changed?.Invoke();
        stages.StartNewRun();
    }
    private void Fail(string message)
    {
        LastError = message;
        Status = message;
        Changed?.Invoke();
        Debug.LogWarning(message, this);
    }

    public Progress Capture()
    {
        var offlineSnapshot = offline ? offline.Capture() : null;
        var data = new Progress
        {
            savedUtc = CaptureTimestamp(),
            stage = stages.CurrentStage,
            seed = stages.CurrentSeed,
            inventory = inventory.ExportProgress(),
            research = research.ExportProgress(),
            baseHealth = station.CurrentHP,
            stageLevel = stages.StageLevel,
            stagePoints = stages.StagePoints,
            offline = offlineSnapshot,
            hasOfflineSnapshot = offlineSnapshot != null,
            offlinePointRemainder = offlinePointRemainder,
            runUpgrades = RunUpgradeManager.Instance ? RunUpgradeManager.Instance.ExportProgress() : "",
            baseLevel = starterTurret.Level,
            baseGrade = starterTurret.Grade,
            baseCooldown = starterTurret.AttackCooldown,
            miningElapsed = collector.Elapsed,
            cameraPosition = cameraControl.transform.position,
            cameraSize = cameraControl.GetComponent<Camera>().orthographicSize
        };
        for (int i = 0; i < wallet.AccountCount; i++)
        {
            var account = wallet.GetAccount(i);
            data.accounts.Add(new Account { type = account.type, balance = account.Balance, earned = account.TotalEarned, remainder = account.Remainder });
        }
        foreach (var item in inventory.Items)
            if (item.IsDeployed)
                data.deployments.Add(new Deployment { id = item.Id, position = item.Deployed.transform.position, cooldown = item.Deployed.AttackCooldown });
        foreach (var monster in Monster.Active)
            if (monster && !monster.IsDead)
                data.monsters.Add(monster.CaptureProgress());
        foreach (var beacon in stages.Map.Beacons)
            data.beacons.Add(new Beacon { elapsed = beacon.Elapsed, nextType = beacon.NextType });
        return data;
    }
    private void Restore(Progress data)
    {
        offlinePointRemainder = data.offlinePointRemainder;
        foreach (var account in data.accounts)
        {
            wallet.RestoreAccount(account.type, account.balance, account.earned);
            wallet.RestoreRemainder(account.type, account.remainder);
        }
        if (!research.ImportProgress(data.research) || !inventory.ImportProgress(data.inventory))
            throw new InvalidDataException("Inventory/mutation data is invalid.");
        if (RunUpgradeManager.Instance && !string.IsNullOrEmpty(data.runUpgrades) && !RunUpgradeManager.Instance.ImportProgress(data.runUpgrades))
            throw new InvalidDataException("Run upgrade data is invalid.");
        starterTurret.SetGrade(data.baseGrade);
        starterTurret.SetLevel(data.baseLevel);
        starterTurret.RestoreCooldown(data.baseCooldown);
        collector.RestoreProgress(data.miningElapsed);
        foreach (var deployment in data.deployments)
        {
            if (!construction.RestoreDeployment(deployment.id, deployment.position, out BaseTurret turret))
                throw new InvalidDataException("A saved turret cannot be placed on this map: " + deployment.id);
            turret.RestoreCooldown(deployment.cooldown);
        }
        var clone = GetComponent<CClone>();
        foreach (var state in data.monsters)
        {
            var prefab = monsterPrefabs.FirstOrDefault(m => m && m.Kind == state.kind && m.IsFragment == state.fragment);
            if (!prefab)
                throw new InvalidDataException("Monster prefab missing: " + state.kind);
            var monster = clone.Create(prefab, state.position, Quaternion.identity);
            monster.RestoreProgress(state, station);
            if (data.version == 1 || state.difficulty != stages.StageLevel)
                monster.ApplyStageLevel(stages.StageLevel);
        }
        for (int i = 0; i < Mathf.Min(data.beacons.Count, stages.Map.Beacons.Count); i++)
            stages.Map.Beacons[i].RestoreProgress(data.beacons[i].elapsed, data.beacons[i].nextType);
        station.RestoreSnapshot(data.baseHealth);
        cameraControl.RestoreView(data.cameraPosition, data.cameraSize);
        construction.Cancel();
        Status = "Progress restored.";
    }
    private static string Hash(string value)
    {
        using (var algorithm = SHA256.Create())
            return Convert.ToBase64String(algorithm.ComputeHash(Encoding.UTF8.GetBytes(value)));
    }
    private bool TryRead(string path, out Progress data)
    {
        data = null;
        if (!File.Exists(path))
            return false;
        try
        {
            if (new FileInfo(path).Length > 8 * 1024 * 1024)
                return false;
            var envelope = JsonUtility.FromJson<Envelope>(File.ReadAllText(path));
            if (envelope == null || envelope.version != 1 || string.IsNullOrEmpty(envelope.payload) || envelope.checksum != Hash(envelope.payload))
                return false;
            // Validate the original checksum first, then migrate JSON keys in memory.
            // JsonUtility does not honor FormerlySerializedAs for this JSON field.
            string payload = System.Text.RegularExpressions.Regex.Replace(envelope.payload,
                "\"supplyPerKill\"(?=\\s*:)", "\"researchSpecimensPerKill\"");
            var parsed = JsonUtility.FromJson<Progress>(payload);
            NormalizeLegacySnapshot(parsed);
            if (!Valid(parsed))
                return false;
            data = parsed;
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { return false; }
    }
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static void NormalizeLegacySnapshot(Progress data)
    {
        if (data == null)
            return;
        // JsonUtility materializes absent inline classes. Null checks cannot identify old snapshots.
        if (data.version < 3)
        {
            data.hasOfflineSnapshot = false;
            data.offline = null;
        }
        else if (data.version == 3)
            data.hasOfflineSnapshot = true;
    }
    private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
    private bool Valid(Progress data)
    {
        if (data == null || data.version < 1 || data.version > 4 || data.stage < 1 || data.stage > 100000 || data.baseHealth < 0 || data.baseLevel < 1 || data.baseGrade < 1
            || data.stageLevel < 0 || data.stagePoints < 0
            || double.IsNaN(data.offlinePointRemainder) || double.IsInfinity(data.offlinePointRemainder) || data.offlinePointRemainder < 0 || data.offlinePointRemainder >= 1
            || (data.hasOfflineSnapshot && (data.offline == null || !data.offline.IsValid()))
            || !Finite(data.miningElapsed) || !Finite(data.baseCooldown) || !Finite(data.cameraPosition) || !Finite(data.cameraSize)
            || string.IsNullOrEmpty(data.inventory) || string.IsNullOrEmpty(data.research)
            || data.accounts == null || data.deployments == null || data.monsters == null || data.beacons == null
            || data.deployments.Count > 128 || data.monsters.Count > 1000 || data.beacons.Count > 100)
            return false;
        var currencies = new HashSet<CurrencyType>();
        foreach (var a in data.accounts)
            if (a == null || !currencies.Add(a.type) || a.balance < 0 || a.earned < 0 || double.IsNaN(a.remainder) || double.IsInfinity(a.remainder) || a.remainder < 0 || a.remainder >= 1)
                return false;
        if (!currencies.Contains(CurrencyType.Iron) || !currencies.Contains(CurrencyType.ResearchSpecimens) || !currencies.Contains(CurrencyType.MutationPoints))
            return false;
        var ids = new HashSet<string>();
        foreach (var d in data.deployments)
            if (d == null || string.IsNullOrEmpty(d.id) || !ids.Add(d.id) || !Finite(d.position) || !Finite(d.cooldown))
                return false;
        foreach (var m in data.monsters)
            if (m == null || m.health < 1 || m.difficulty < 1 || !Finite(m.position) || !Finite(m.attackTimer) || m.route == null || m.route.Length > 10000
                || m.routeIndex < 0 || m.routeIndex > m.route.Length || !Finite(m.poison) || !Finite(m.slow)
                || !monsterPrefabs.Any(p => p && p.Kind == m.kind && p.IsFragment == m.fragment))
                return false;
        foreach (var b in data.beacons)
            if (b == null || !Finite(b.elapsed) || b.nextType < 0)
                return false;
        return true;
    }
    [Serializable]
    private sealed class Envelope
    {
        public int version = 1; public string checksum, payload;
    }
    [Serializable]
    public sealed class Progress
    {
        public int version = 4, stage, seed, baseHealth, baseLevel, baseGrade, stageLevel;
        public long stagePoints;
        public OfflineSnapshot offline;
        public bool hasOfflineSnapshot;
        public double offlinePointRemainder;
        public string runUpgrades;
        public string savedUtc, inventory, research;
        public float miningElapsed, baseCooldown, cameraSize;
        public Vector3 cameraPosition;
        public List<Account> accounts = new List<Account>();
        public List<Deployment> deployments = new List<Deployment>();
        public List<Monster.Progress> monsters = new List<Monster.Progress>();
        public List<Beacon> beacons = new List<Beacon>();
    }
    [Serializable]
    public sealed class Account
    {
        public CurrencyType type; public int balance; public long earned; public double remainder;
    }
    [Serializable]
    public sealed class Deployment
    {
        public string id; public Vector3 position; public float cooldown;
    }
    [Serializable]
    public sealed class Beacon
    {
        public float elapsed; public int nextType;
    }
}
