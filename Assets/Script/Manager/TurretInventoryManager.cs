using System;
using System.Collections.Generic;
using System.Linq;
using SpartaPlanet.Economy;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    [Serializable]
    public sealed class OwnedTurret
    {
        [SerializeField] private string id;
        [SerializeField] private TurretKind kind;
        [SerializeField] private int grade = 1;
        [SerializeField] private int upgradeLevel = 1;
        [SerializeField] private int slotIndex;
        [NonSerialized] private BaseTurret deployed;

        public string Id => id;
        public TurretKind Kind => kind;
        public int Grade => grade;
        public int UpgradeLevel => upgradeLevel;
        public int SlotIndex => slotIndex;
        internal void SetSlot(int value) => slotIndex = value;
        public BaseTurret Deployed => deployed;
        public bool IsDeployed => deployed;

        internal OwnedTurret(string identity, TurretKind type, int tier, int level = 1)
        {
            id = identity;
            kind = type;
            grade = tier;
            upgradeLevel = level;
        }
        internal void Deploy(BaseTurret turret) => deployed = turret;
        internal void SetLevel(int value) => upgradeLevel = Mathf.Max(1, value);
        internal void MergeFrom(OwnedTurret source)
        {
            grade++;
            upgradeLevel = Mathf.Max(upgradeLevel, source.upgradeLevel);
        }
    }

    /// <summary>Owns supply draws, individual turret identities, merging and persistent ownership.</summary>
    [DefaultExecutionOrder(-80), DisallowMultipleComponent]
    public sealed class TurretInventoryManager : MonoBehaviour
    {
        [SerializeField] private CurrencyManager wallet;
        [SerializeField] private TurretConstructionManager construction;
        [SerializeField, Range(1, 128)] private int capacity = 24;
        [SerializeField, Range(1, 10)] private int maximumGrade = 5;
        [UnityEngine.Serialization.FormerlySerializedAs("supplyCost")]
        [SerializeField, Min(1)] private int researchSpecimenCost = 5;
        [Tooltip("Relative draw weights for grades 1, 2, 3... Zero means never drawn.")]
        [SerializeField] private int[] gradeWeights = { 75, 20, 5, 0, 0 };
        [SerializeField] private string saveKey = "SpartaPlanet.Turrets.v1";
        [SerializeField] private List<OwnedTurret> items = new List<OwnedTurret>();
        private bool mutating;

        public event Action Changed;
        public IReadOnlyList<OwnedTurret> Items => items;
        public int Count => items.Count;
        public int Capacity => Mathf.Clamp(capacity, 1, 128);
        public int MaximumGrade => Mathf.Clamp(maximumGrade, 1, 10);
        public int ResearchSpecimenCost => Mathf.Max(1, researchSpecimenCost);
        public string LastMessage { get; private set; } = "몬스터를 처치하여 연구표본을 획득하세요.";
        public bool CanAct => construction && construction.CanAct && !mutating;
        private string SaveKey
        {
            get
            {
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("SpartaPlanet.Research.Test", false))
                    return saveKey + ".Verification";
#endif
                return saveKey;
            }
        }

        private void Awake()
        {
            if (!SaveManager.Instance)
                LoadProgress();
        }
        private void OnApplicationPause(bool paused)
        {
            if (paused)
                SaveProgress();
        }
        private void OnApplicationQuit() => SaveProgress();

        public OwnedTurret Find(string id) => string.IsNullOrEmpty(id) ? null : items.Find(item => item.Id == id);
        public OwnedTurret FindUndeployed(TurretKind kind) => items.Find(item => item.Kind == kind && !item.IsDeployed);
        public OwnedTurret FindDeployed(BaseTurret turret) => turret ? items.Find(item => item.Deployed == turret) : null;

        public bool CanRequestSupply(out string reason)
        {
            reason = "";
            if (!CanAct)
                reason = "Supply unavailable during a transition or after defeat.";
            else if (Count >= Capacity)
                reason = "Storage full. Merge two stored turrets first.";
            else if (!wallet || !wallet.CanAfford(CurrencyType.ResearchSpecimens, ResearchSpecimenCost))
                reason = "연구표본이 부족합니다.";
            else if (EligiblePlans().Count == 0 || GradeWeightTotal() == 0)
                reason = "No valid supply rewards configured.";
            return reason.Length == 0;
        }

        public bool TryRequestSupply(out OwnedTurret acquired)
        {
            acquired = null;
            if (!CanRequestSupply(out string reason))
                return ReportFailure(reason);

            var candidates = EligiblePlans();
            double total = candidates.Sum(plan => (double)plan.supplyWeight);
            double roll = UnityEngine.Random.value * total;
            TurretPlan selected = candidates[candidates.Count - 1];
            foreach (var plan in candidates)
            {
                roll -= plan.supplyWeight;
                if (roll < 0)
                {
                    selected = plan;
                    break;
                }
            }
            int tier = RollGrade();
            mutating = true;
            try
            {
                // Validate capacity and the reward pool before spending; wallet events cannot re-enter this transaction.
                if (!wallet.TrySpend(CurrencyType.ResearchSpecimens, ResearchSpecimenCost))
                    return false;
                acquired = new OwnedTurret(Guid.NewGuid().ToString("N"), selected.kind, tier);
                acquired.SetSlot(FirstFreeSlot());
                items.Add(acquired);
                LastMessage = "Supply received: " + selected.kind + " / G" + tier;
                SaveProgress();
            }
            finally { mutating = false; }
            Changed?.Invoke();
            return true;
        }

        public bool CanMerge(string sourceId, string targetId, out string reason)
        {
            reason = "";
            var source = Find(sourceId);
            var target = Find(targetId);
            if (!CanAct)
                reason = "Cannot merge now.";
            else if (source == null || target == null || source == target)
                reason = "Drop onto a different stored turret.";
            else if (source.IsDeployed || target.IsDeployed)
                reason = "Recall deployed turrets before merging.";
            else if (construction.PendingItemId == sourceId || construction.PendingItemId == targetId)
                reason = "Cancel placement before merging.";
            else if (source.Kind != target.Kind || source.Grade != target.Grade)
                reason = "Merge needs the same type AND grade.";
            else if (source.Grade >= MaximumGrade)
                reason = "Maximum grade reached.";
            return reason.Length == 0;
        }

        public bool TryMerge(string sourceId, string targetId)
        {
            if (!CanMerge(sourceId, targetId, out string reason))
                return ReportFailure(reason);
            var source = Find(sourceId);
            var target = Find(targetId);
            mutating = true;
            try
            {
                target.MergeFrom(source);
                items.Remove(source);
                LastMessage = "Merged: " + target.Kind + " / G" + target.Grade;
                SaveProgress();
            }
            finally { mutating = false; }
            Changed?.Invoke();
            return true;
        }

        public OwnedTurret AtSlot(int index) => items.Find(item => item.SlotIndex == index);

        private int FirstFreeSlot()
        {
            for (int i = 0; i < Capacity; i++)
            {
                if (AtSlot(i) == null)
                    return i;
            }
            return -1;
        }

        public bool TryMoveToSlot(string id, int targetIndex)
        {
            var source = Find(id);
            if (!CanAct || source == null || targetIndex < 0 || targetIndex >= Mathf.Max(Capacity, Count))
                return false;
            var target = AtSlot(targetIndex);
            if (source == target)
                return false;
            int previous = source.SlotIndex;
            source.SetSlot(targetIndex);
            target?.SetSlot(previous);
            LastMessage = target == null ? "포탑 위치를 이동했습니다." : "두 포탑의 위치를 바꿨습니다.";
            SaveProgress();
            Changed?.Invoke();
            return true;
        }

        internal bool Attach(string id, BaseTurret turret)
        {
            var item = Find(id);
            if (item == null || item.IsDeployed || !turret || turret.Kind != item.Kind)
                return false;
            turret.SetGrade(item.Grade);
            turret.SetLevel(item.UpgradeLevel);
            item.Deploy(turret);
            var link = turret.GetComponent<CStoredTurret>() ?? turret.gameObject.AddComponent<CStoredTurret>();
            link.Bind(this, id);
            Changed?.Invoke();
            return true;
        }

        public bool TryRecall(string id)
        {
            var item = Find(id);
            if (!CanAct || item == null || !item.IsDeployed)
                return ReportFailure("Select a deployed turret to recall.");
            var turret = item.Deployed;
            item.SetLevel(turret.Level);
            item.Deploy(null);
            construction.Cancel();
            turret.gameObject.SetActive(false);
            Destroy(turret.gameObject);
            LastMessage = "Turret returned to storage.";
            SaveProgress();
            Changed?.Invoke();
            return true;
        }

        internal void RecordLevel(string id, BaseTurret turret)
        {
            var item = Find(id);
            if (item == null || item.Deployed != turret)
                return;
            item.SetLevel(turret.Level);
            SaveProgress();
            Changed?.Invoke();
        }

        internal void ReleaseDeployment(string id, BaseTurret turret)
        {
            var item = Find(id);
            if (item == null || !ReferenceEquals(item.Deployed, turret))
                return;
            item.Deploy(null);
            Changed?.Invoke();
        }

        public void ResetForStage()
        {
            // Ownership and grade survive travel; only deployment and run upgrades reset.
            foreach (var item in items)
            {
                item.Deploy(null);
                item.SetLevel(1);
            }
            SaveProgress();
            Changed?.Invoke();
        }

        private List<TurretPlan> EligiblePlans()
        {
            var result = new List<TurretPlan>();
            if (!construction)
                return result;
            for (int i = 0; i < construction.PlanCount; i++)
            {
                var plan = construction.Plan(i);
                if (plan.prefab && plan.supplyWeight > 0 && construction.IsPlanUnlocked(i))
                    result.Add(plan);
            }
            return result;
        }

        private double GradeWeightTotal()
        {
            double total = 0;
            if (gradeWeights != null)
                for (int i = 0; i < Mathf.Min(MaximumGrade, gradeWeights.Length); i++)
                    total += Math.Max(0, gradeWeights[i]);
            return total;
        }

        private int RollGrade()
        {
            double roll = UnityEngine.Random.value * GradeWeightTotal();
            int fallback = 1;
            for (int i = 0; i < Mathf.Min(MaximumGrade, gradeWeights.Length); i++)
            {
                if (gradeWeights[i] <= 0)
                    continue;
                fallback = i + 1;
                roll -= gradeWeights[i];
                if (roll < 0)
                    return i + 1;
            }
            return fallback;
        }

        private bool ReportFailure(string message)
        {
            LastMessage = message;
            Changed?.Invoke();
            return false;
        }

        public string ExportProgress() => JsonUtility.ToJson(new SaveData { items = items.ToArray() });
        public bool ImportProgress(string json)
        {
            if (items.Any(item => item.IsDeployed) || mutating)
                return false;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(json);
                if (data == null || data.version < 1 || data.version > 2 || data.items == null || data.items.Length > 128)
                    return false;
                var identities = new HashSet<string>();
                foreach (var item in data.items)
                    if (item == null || string.IsNullOrWhiteSpace(item.Id) || !identities.Add(item.Id)
                        || !Enum.IsDefined(typeof(TurretKind), item.Kind) || item.Grade < 1 || item.Grade > 10
                        || item.UpgradeLevel < 1 || item.UpgradeLevel > 100000)
                        return false;
                var occupied = new HashSet<int>();
                for (int i = 0; i < data.items.Length; i++)
                {
                    var item = data.items[i];
                    if (data.version == 1)
                        item.SetSlot(i);
                    if (item.SlotIndex < 0 || item.SlotIndex >= Mathf.Max(Capacity, data.items.Length) || !occupied.Add(item.SlotIndex))
                        return false;
                }
                items = new List<OwnedTurret>(data.items);
                Changed?.Invoke();
                return true;
            }
            catch (ArgumentException) { return false; }
        }

        public void SaveProgress()
        {
            if (SaveManager.Instance)
            {
                SaveManager.Instance.RequestSave();
                return;
            }
            PlayerPrefs.SetString(SaveKey, ExportProgress());
            PlayerPrefs.Save();
        }
        public void ClearProgress()
        {
            items.Clear();
            LastMessage = "몬스터를 처치하여 연구표본을 획득하세요.";
            Changed?.Invoke();
        }
        public void DeleteLegacySave() => PlayerPrefs.DeleteKey(SaveKey);
        public void LoadProgress()
        {
            if (PlayerPrefs.HasKey(SaveKey) && !ImportProgress(PlayerPrefs.GetString(SaveKey)))
                Debug.LogWarning("Turret save could not be read; existing inventory was kept.", this);
        }

        [Serializable]
        private sealed class SaveData
        {
            public int version = 2; public OwnedTurret[] items;
        }
    }
}
