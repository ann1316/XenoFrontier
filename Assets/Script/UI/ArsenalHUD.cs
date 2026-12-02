using System.Collections.Generic;
using SpartaPlanet.Economy;
using UnityEngine;
using UnityEngine.UI;

namespace SpartaPlanet.Combat
{
    [RequireComponent(typeof(CClone))]
    public sealed class ArsenalHUD : MonoBehaviour
    {
        [SerializeField] private TurretConstructionManager construction;
        [SerializeField] private TurretInventoryManager inventory;
        [SerializeField] private CurrencyManager wallet;
        [SerializeField] private Button toggleButton, supplyButton, closeButton, upgradeButton, recallButton;
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private RectTransform slotRoot, tooltip, dragGhost, detailPanel;
        [SerializeField] private TurretInventorySlot slotPrefab;
        [SerializeField] private List<TurretInventorySlot> slots = new List<TurretInventorySlot>();
        [SerializeField] private Text capacityLabel, supplyLabel, messageLabel, tooltipText, dragText, detailText;
        private string draggingId;
        private string tooltipId;
        private bool wasAbleToAct;

        public bool IsOpen => inventoryPanel && inventoryPanel.activeSelf;
        public bool TooltipVisible => tooltip && tooltip.gameObject.activeSelf;
        public bool IsDragging => !string.IsNullOrEmpty(draggingId);
        public IReadOnlyList<TurretInventorySlot> Slots => slots;
        public Button SupplyButton => supplyButton;

        private void Awake()
        {
            if (!inventory || !construction || !inventoryPanel) return;
            toggleButton.onClick.AddListener(Toggle);
            closeButton.onClick.AddListener(Close);
            supplyButton.onClick.AddListener(RequestSupply);
            upgradeButton.onClick.AddListener(UpgradeSelected);
            recallButton.onClick.AddListener(RecallSelected);
            EnsureSlots();
            HideTooltip();
            EndItemDrag();
            inventoryPanel.SetActive(false);
        }

        private void OnEnable()
        {
            if (!inventory || !construction || !wallet) return;
            inventory.Changed += Refresh;
            if (RunUpgradeManager.Instance) RunUpgradeManager.Instance.Changed += Refresh;
            if (PermanentUpgradeManager.Instance) PermanentUpgradeManager.Instance.Changed += Refresh;
            construction.Changed += Refresh;
            wallet.Changed += OnWalletChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (inventory) inventory.Changed -= Refresh;
            if (RunUpgradeManager.Instance) RunUpgradeManager.Instance.Changed -= Refresh;
            if (PermanentUpgradeManager.Instance) PermanentUpgradeManager.Instance.Changed -= Refresh;
            if (construction) construction.Changed -= Refresh;
            if (wallet) wallet.Changed -= OnWalletChanged;
            EndItemDrag();
            HideTooltip();
        }

        private void OnWalletChanged(CurrencyType type) => Refresh();

        public void Toggle()
        {
            if (IsOpen) Close();
            else { inventoryPanel.SetActive(true); Refresh(); }
        }

        public void Close()
        {
            inventoryPanel.SetActive(false);
            EndItemDrag();
            HideTooltip();
            construction.Cancel();
        }

        public void ResetForStage()
        {
            EndItemDrag();
            HideTooltip();
            Refresh();
        }

        private void RequestSupply()
        {
            inventory.TryRequestSupply(out _);
            Refresh();
        }

        private void UpgradeSelected()
        {
            var turret = construction.Selected;
            if (construction.CanAct && turret)
                construction.Say(turret.TryUpgrade(wallet) ? "Upgrade complete." : "Not enough minerals or maximum level.");
            Refresh();
        }

        private void RecallSelected()
        {
            var item = inventory.FindDeployed(construction.Selected);
            if (item != null) inventory.TryRecall(item.Id);
            Refresh();
        }

        public void ClickItem(string id)
        {
            HideTooltip();
            if (inventory.Find(id) == null || !construction.CanAct) return;
            construction.BeginPlacement(id);
            Refresh();
        }

        public void BeginItemDrag(string id, Vector2 screenPosition)
        {
            var item = inventory.Find(id);
            if (item == null || item.IsDeployed || !inventory.CanAct) return;
            construction.Cancel();
            draggingId = id;
            construction.SetInventoryDragging(true);
            HideTooltip();
            dragGhost.gameObject.SetActive(true);
            dragGhost.SetAsLastSibling();
            dragText.text = item.Kind + " G" + item.Grade;
            MoveItemDrag(screenPosition);
        }

        public void MoveItemDrag(Vector2 screenPosition)
        {
            if (IsDragging) PositionOverlay(dragGhost, screenPosition);
        }

        public void DropItem(string targetId)
        {
            if (!IsDragging) return;
            string source = draggingId;
            EndItemDrag();
            inventory.TryMerge(source, targetId);
            Refresh();
        }

        public void EndItemDrag()
        {
            draggingId = null;
            if (dragGhost) dragGhost.gameObject.SetActive(false);
            if (construction) construction.SetInventoryDragging(false);
        }

        public void ShowTooltip(string id, Vector2 screenPosition)
        {
            if (IsDragging || !IsOpen || inventory.Find(id) == null) { HideTooltip(); return; }
            tooltipId = id;
            tooltipText.text = Describe(id);
            tooltip.gameObject.SetActive(true);
            tooltip.SetAsLastSibling();
            PositionOverlay(tooltip, screenPosition);
        }

        public void HideTooltip()
        {
            tooltipId = null;
            if (tooltip) tooltip.gameObject.SetActive(false);
        }

        public string Describe(string id)
        {
            var item = inventory.Find(id);
            if (item == null) return "";
            int index = construction.PlanIndex(item.Kind);
            if (index < 0) return "Turret definition missing.";
            var prefab = construction.Plan(index).prefab;
            string stats = item.Kind == TurretKind.Slow
                ? "Aura radius: " + prefab.GetComponent<CSlowAura>().PreviewRadius(item.Grade, item.UpgradeLevel).ToString("0.00")
                    + "\nSlow: " + (prefab.GetComponent<CSlowAura>().Reduction * 100).ToString("0") + "%"
                : "Damage: " + prefab.PreviewDamage(item.Grade, item.UpgradeLevel)
                    + "\nShot interval: " + prefab.EffectiveInterval.ToString("0.00") + "s"
                    + "\nRange: " + prefab.EffectiveRange.ToString("0.0");
            string effect = item.Kind == TurretKind.Basic ? "Hits one enemy."
                : item.Kind == TurretKind.Explosive ? "Damages enemies around the target."
                : item.Kind == TurretKind.Chain ? "Bounces between enemies; damage grows."
                : "Slows nearby enemies continuously.";
            string action = item.IsDeployed ? "DEPLOYED / Click to select. Recall to merge."
                : item.Grade >= inventory.MaximumGrade ? "MAX GRADE / Click to place."
                : "Click: place on map\nDrag: merge with same type + grade (2 -> 1)";
            return item.Kind.ToString().ToUpper() + " / G" + item.Grade + " / Lv." + item.UpgradeLevel
                + "\n\n" + stats + "\n" + effect + "\n\n" + action;
        }

        private void PositionOverlay(RectTransform overlay, Vector2 screen)
        {
            var canvas = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out Vector2 local);
            float x = Mathf.Clamp(local.x + 18f, canvas.rect.xMin + 8f, canvas.rect.xMax - overlay.rect.width - 8f);
            float y = Mathf.Clamp(local.y - 18f, canvas.rect.yMin + overlay.rect.height + 8f, canvas.rect.yMax - 8f);
            overlay.localPosition = new Vector3(x, y, 0f);
        }

        private void EnsureSlots()
        {
            int wanted = Mathf.Max(inventory.Capacity, inventory.Count);
            while (slots.Count < wanted)
            {
                var slot = GetComponent<CClone>().Create(slotPrefab, Vector3.zero, Quaternion.identity);
                slot.transform.SetParent(slotRoot, false);
                slots.Add(slot);
            }
            for (int i = 0; i < slots.Count; i++) slots[i].gameObject.SetActive(i < wanted);
            var grid = slotRoot.GetComponent<GridLayoutGroup>();
            int columns = Mathf.Max(1, grid.constraintCount);
            int rows = Mathf.CeilToInt(wanted / (float)columns);
            slotRoot.sizeDelta = new Vector2(slotRoot.sizeDelta.x, rows * (grid.cellSize.y + grid.spacing.y));
        }

        private void Refresh()
        {
            if (!inventory || !construction || !wallet || !inventoryPanel) return;
            EnsureSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                var item = i < inventory.Count ? inventory.Items[i] : null;
                int index = item != null ? construction.PlanIndex(item.Kind) : -1;
                slots[i].Bind(this, item, index >= 0 ? construction.Plan(index) : null,
                    item != null && construction.PendingItemId == item.Id);
            }
            capacityLabel.text = "TURRET STORAGE   " + inventory.Count + " / " + inventory.Capacity;
            supplyLabel.text = "REQUEST SUPPLY  /  " + inventory.SupplyCost + " SP";
            supplyButton.interactable = inventory.CanRequestSupply(out string reason);
            messageLabel.text = inventory.Count >= inventory.Capacity ? reason
                : construction.IsBuilding ? construction.Message : inventory.LastMessage;
            RefreshSelectedTurret();
            if (!string.IsNullOrEmpty(tooltipId))
            {
                if (inventory.Find(tooltipId) == null) HideTooltip();
                else tooltipText.text = Describe(tooltipId);
            }
        }

        private void RefreshSelectedTurret()
        {
            var turret = construction.Selected;
            detailPanel.gameObject.SetActive(turret && !construction.IsBuilding);
            if (!turret) return;
            var item = inventory.FindDeployed(turret);
            detailText.text = turret.Kind.ToString().ToUpper() + " / G" + turret.Grade + " / Lv." + turret.Level
                + (turret.Kind == TurretKind.Slow ? "\nAura: " + turret.GetComponent<CSlowAura>().Radius.ToString("0.00")
                    : "\nDamage: " + turret.Damage + " / Interval: " + turret.EffectiveInterval.ToString("0.00") + "s");
            upgradeButton.GetComponentInChildren<Text>().text = turret.Level >= turret.MaximumLevel
                ? "MAX LEVEL" : "UPGRADE / " + turret.UpgradeCost + " MINERALS";
            upgradeButton.interactable = construction.CanAct && turret.Level < turret.MaximumLevel
                && wallet.CanAfford(CurrencyType.Iron, turret.UpgradeCost);
            recallButton.interactable = construction.CanAct && item != null;
            recallButton.GetComponentInChildren<Text>().text = item != null ? "RECALL TO STORAGE" : "BASE TURRET";
        }

        private void Update()
        {
            if (!construction || !inventoryPanel) return;
            if (wasAbleToAct != construction.CanAct) { wasAbleToAct = construction.CanAct; Refresh(); }
            if (!construction.CanAct || construction.ResearchOpen)
            {
                EndItemDrag();
                HideTooltip();
                if (construction.ResearchOpen) inventoryPanel.SetActive(false);
            }
            if (IsDragging && !construction.InventoryDragging) EndItemDrag();
        }

        public static Color GradeColor(int grade)
        {
            switch (grade)
            {
                case 1: return new Color(0.5f, 0.65f, 0.75f);
                case 2: return new Color(0.25f, 0.8f, 0.45f);
                case 3: return new Color(0.2f, 0.6f, 1f);
                case 4: return new Color(0.75f, 0.4f, 1f);
                default: return new Color(1f, 0.7f, 0.2f);
            }
        }

        public static Color KindColor(TurretKind kind) => kind == TurretKind.Basic ? new Color(0.25f, 0.8f, 1f)
            : kind == TurretKind.Explosive ? new Color(1f, 0.55f, 0.2f)
            : kind == TurretKind.Chain ? new Color(0.8f, 0.45f, 1f) : new Color(0.3f, 1f, 0.7f);
    }
}
