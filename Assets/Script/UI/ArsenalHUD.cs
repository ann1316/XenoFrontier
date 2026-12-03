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
        [SerializeField] private ResearchHUD researchHUD;
        [SerializeField] private Button toggleButton, supplyButton, closeButton, upgradeButton, recallButton;
        [SerializeField] private GameObject inventoryPanel;
        [SerializeField] private RectTransform slotRoot, tooltip, dragGhost, detailPanel;
        [SerializeField] private TurretInventorySlot slotPrefab;
        [SerializeField] private List<TurretInventorySlot> slots = new List<TurretInventorySlot>();
        [SerializeField] private Text capacityLabel, supplyLabel, messageLabel, tooltipText, dragText, detailText;
        [SerializeField] private Image dragIcon;
        [SerializeField] private UITheme theme;
        private Text toggleLabel;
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
            if (!inventory || !construction || !inventoryPanel)
                return;
            toggleButton.onClick.AddListener(Toggle);
            closeButton.onClick.AddListener(Close);
            supplyButton.onClick.AddListener(RequestSupply);
            upgradeButton.onClick.AddListener(UpgradeSelected);
            recallButton.onClick.AddListener(RecallSelected);
            EnsureSlots();
            toggleLabel = toggleButton.GetComponentInChildren<Text>();
            HideTooltip();
            EndItemDrag();
            inventoryPanel.SetActive(false);
        }

        private void OnEnable()
        {
            if (!inventory || !construction || !wallet)
                return;
            inventory.Changed += Refresh;
            if (RunUpgradeManager.Instance)
                RunUpgradeManager.Instance.Changed += Refresh;
            if (PermanentUpgradeManager.Instance)
                PermanentUpgradeManager.Instance.Changed += Refresh;
            construction.Changed += Refresh;
            wallet.Changed += OnWalletChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (inventory)
                inventory.Changed -= Refresh;
            if (RunUpgradeManager.Instance)
                RunUpgradeManager.Instance.Changed -= Refresh;
            if (PermanentUpgradeManager.Instance)
                PermanentUpgradeManager.Instance.Changed -= Refresh;
            if (construction)
                construction.Changed -= Refresh;
            if (wallet)
                wallet.Changed -= OnWalletChanged;
            EndItemDrag();
            HideTooltip();
        }

        private void OnWalletChanged(CurrencyType type) => Refresh();

        public void Toggle()
        {
            if (IsOpen)
                Close();
            else
            {
                if (researchHUD)
                    researchHUD.Close();
                inventoryPanel.SetActive(true);
                Refresh();
            }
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
            if (item != null)
                inventory.TryRecall(item.Id);
            Refresh();
        }

        public void ClickItem(string id)
        {
            HideTooltip();
            if (inventory.Find(id) == null || !construction.CanAct)
                return;
            construction.BeginPlacement(id);
            Refresh();
        }

        public void BeginItemDrag(string id, Vector2 screenPosition)
        {
            var item = inventory.Find(id);
            if (item == null || !inventory.CanAct)
                return;
            construction.Cancel();
            draggingId = id;
            construction.SetInventoryDragging(true);
            HideTooltip();
            dragGhost.gameObject.SetActive(true);
            dragGhost.SetAsLastSibling();
            dragText.text = UITheme.TurretName(item.Kind) + " G" + item.Grade;
            if (dragIcon)
            {
                dragIcon.sprite = theme ? theme.TurretIcon(item.Kind) : construction.Plan(construction.PlanIndex(item.Kind)).icon;
                dragIcon.color = Color.white;
                dragIcon.preserveAspect = true;
            }
            MoveItemDrag(screenPosition);
        }

        public void MoveItemDrag(Vector2 screenPosition)
        {
            if (IsDragging)
                PositionOverlay(dragGhost, screenPosition);
        }

        public void DropItem(string targetId)
        {
            var target = inventory.Find(targetId);
            if (target != null)
                DropOnSlot(target.SlotIndex);
        }

        public void DropOnSlot(int index)
        {
            if (!IsDragging)
                return;
            string source = draggingId;
            EndItemDrag();
            var target = inventory.AtSlot(index);
            if (target != null && inventory.CanMerge(source, target.Id, out _))
                inventory.TryMerge(source, target.Id);
            else
                inventory.TryMoveToSlot(source, index);
            Refresh();
        }

        public void EndItemDrag()
        {
            draggingId = null;
            if (dragGhost)
                dragGhost.gameObject.SetActive(false);
            if (construction)
                construction.SetInventoryDragging(false);
        }

        public void ShowTooltip(string id, Vector2 screenPosition)
        {
            if (IsDragging || !IsOpen || inventory.Find(id) == null)
            {
                HideTooltip();
                return;
            }
            tooltipId = id;
            tooltipText.text = Describe(id);
            tooltip.gameObject.SetActive(true);
            tooltip.SetAsLastSibling();
            PositionOverlay(tooltip, screenPosition);
        }

        public void HideTooltip()
        {
            tooltipId = null;
            if (tooltip)
                tooltip.gameObject.SetActive(false);
        }

        public string Describe(string id)
        {
            var item = inventory.Find(id);
            if (item == null)
                return "";
            int index = construction.PlanIndex(item.Kind);
            if (index < 0)
                return "포탑 정보를 찾을 수 없습니다.";
            var prefab = construction.Plan(index).prefab;
            string stats = item.Kind == TurretKind.Slow
                ? "감속 범위: " + prefab.GetComponent<CSlowAura>().PreviewRadius(item.Grade, item.UpgradeLevel).ToString("0.00")
                    + "\n감속: " + (prefab.GetComponent<CSlowAura>().Reduction * 100).ToString("0") + "%"
                : "공격력: " + prefab.PreviewDamage(item.Grade, item.UpgradeLevel)
                    + "\n공격 간격: " + prefab.EffectiveInterval.ToString("0.00") + "초"
                    + "\n사거리: " + prefab.EffectiveRange.ToString("0.0");
            string effect = item.Kind == TurretKind.Basic ? "한 명의 적을 공격합니다."
                : item.Kind == TurretKind.Explosive ? "타겟 주변의 적에게 범위 피해를 줍니다."
                : item.Kind == TurretKind.Chain ? "적 사이를 튕기며 피해량이 증가합니다."
                : "주변 적의 이동속도를 감소시킵니다.";
            string action = item.IsDeployed ? "배치 중 · 클릭하여 선택\n합성하려면 먼저 회수하세요."
                : item.Grade >= inventory.MaximumGrade ? "최대 등급 · 클릭하여 배치"
                : "클릭: 맵에 배치\n드래그: 같은 종류·등급 2개를 합성";
            return UITheme.TurretName(item.Kind) + " / G" + item.Grade + " / Lv." + item.UpgradeLevel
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
            for (int i = 0; i < slots.Count; i++)
                slots[i].gameObject.SetActive(i < wanted);
            var grid = slotRoot.GetComponent<GridLayoutGroup>();
            int columns = Mathf.Max(1, grid.constraintCount);
            int rows = Mathf.CeilToInt(wanted / (float)columns);
            slotRoot.sizeDelta = new Vector2(slotRoot.sizeDelta.x, rows * (grid.cellSize.y + grid.spacing.y));
        }

        private void Refresh()
        {
            if (!inventory || !construction || !wallet || !inventoryPanel)
                return;
            EnsureSlots();
            for (int i = 0; i < slots.Count; i++)
            {
                var item = inventory.AtSlot(i);
                int index = item != null ? construction.PlanIndex(item.Kind) : -1;
                slots[i].Bind(this, item, index >= 0 ? construction.Plan(index) : null,
                    item != null && construction.PendingItemId == item.Id, i);
            }
            capacityLabel.text = "보급 · 보관함   " + inventory.Count + " / " + inventory.Capacity;
            supplyLabel.text = "보급 요청 · 연구표본 " + inventory.ResearchSpecimenCost + "개";
            if (toggleLabel)
                toggleLabel.text = "보급 · 보관함   " + inventory.Count + "/" + inventory.Capacity;
            supplyButton.interactable = inventory.CanRequestSupply(out string reason);
            messageLabel.text = inventory.Count >= inventory.Capacity ? reason
                : construction.IsBuilding ? construction.Message : inventory.LastMessage;
            RefreshSelectedTurret();
            if (!string.IsNullOrEmpty(tooltipId))
            {
                if (inventory.Find(tooltipId) == null)
                    HideTooltip();
                else
                    tooltipText.text = Describe(tooltipId);
            }
        }

        private void RefreshSelectedTurret()
        {
            var turret = construction.Selected;
            detailPanel.gameObject.SetActive(turret && !construction.IsBuilding);
            if (!turret)
                return;
            var item = inventory.FindDeployed(turret);
            detailText.text = UITheme.TurretName(turret.Kind) + " · G" + turret.Grade + " · Lv." + turret.Level
                + (turret.Kind == TurretKind.Slow ? "\n감속 범위 " + turret.GetComponent<CSlowAura>().Radius.ToString("0.00")
                    : "\n공격력 " + turret.Damage + " · 공격 간격 " + turret.EffectiveInterval.ToString("0.00") + "초");
            upgradeButton.GetComponentInChildren<Text>().text = turret.Level >= turret.MaximumLevel
                ? "최대 레벨" : "강화 · " + turret.UpgradeCost + " 광물";
            upgradeButton.interactable = construction.CanAct && turret.Level < turret.MaximumLevel
                && wallet.CanAfford(CurrencyType.Iron, turret.UpgradeCost);
            recallButton.interactable = construction.CanAct && item != null;
            recallButton.GetComponentInChildren<Text>().text = item != null ? "보관함으로 회수" : "기지 기본 포탑";
        }

        private void Update()
        {
            if (!construction || !inventoryPanel)
                return;
            if (wasAbleToAct != construction.CanAct)
            {
                wasAbleToAct = construction.CanAct;
                Refresh();
            }
            if (!construction.CanAct || construction.ResearchOpen)
            {
                EndItemDrag();
                HideTooltip();
                if (construction.ResearchOpen)
                    inventoryPanel.SetActive(false);
            }
            if (IsDragging && !construction.InventoryDragging)
                EndItemDrag();
        }

        public static Color GradeColor(int grade)
        {
            switch (grade)
            {
                case 1:
                    return new Color(0.5f, 0.65f, 0.75f);
                case 2:
                    return new Color(0.25f, 0.8f, 0.45f);
                case 3:
                    return new Color(0.2f, 0.6f, 1f);
                case 4:
                    return new Color(0.75f, 0.4f, 1f);
                default:
                    return new Color(1f, 0.7f, 0.2f);
            }
        }

        public static Color KindColor(TurretKind kind) => kind == TurretKind.Basic ? new Color(0.25f, 0.8f, 1f)
            : kind == TurretKind.Explosive ? new Color(1f, 0.55f, 0.2f)
            : kind == TurretKind.Chain ? new Color(0.8f, 0.45f, 1f) : new Color(0.3f, 1f, 0.7f);
    }
}
