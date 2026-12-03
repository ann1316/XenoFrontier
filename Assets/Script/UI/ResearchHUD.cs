using System.Collections.Generic;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent, RequireComponent(typeof(CClone))]
public sealed class ResearchHUD : MonoBehaviour
{
    [SerializeField] private PermanentUpgradeManager manager;
    [SerializeField] private RunUpgradeManager runManager;
    [SerializeField] private CurrencyManager wallet;
    [SerializeField] private TurretConstructionManager construction;
    [SerializeField] private DefenseBase station;
    [SerializeField] private BaseTurret baseTurret;
    [SerializeField] private GameObject panel;
    [SerializeField] private RectTransform content;
    [SerializeField] private ResearchRow rowPrefab;
    [SerializeField] private Text summary, message;
    [SerializeField] private Button close, manageTurret, attackMode;
    [SerializeField] private Button toggleButton, runTab, mutationTab;
    [SerializeField, Min(50)] private float rowSpacing = 108;
    private bool showPermanent;
    private readonly List<ResearchRow> rows = new List<ResearchRow>();
    public bool IsOpen => panel && panel.activeSelf;
    public IReadOnlyList<ResearchRow> Rows => rows;

    private void Awake()
    {
        close.onClick.AddListener(Close);
        manageTurret.onClick.AddListener(SelectBaseTurret);
        attackMode.onClick.AddListener(manager.ToggleBaseAttack);
        if (toggleButton)
            toggleButton.onClick.AddListener(Toggle);
        if (runTab)
            runTab.onClick.AddListener(ShowRunUpgrades);
        if (mutationTab)
            mutationTab.onClick.AddListener(ShowMutations);
        RebuildRows();
        Close();
    }

    private void OnEnable()
    {
        manager.Changed += Refresh;
        if (runManager)
            runManager.Changed += Refresh;
        construction.Changed += OnConstructionChanged;
    }

    private void OnDisable()
    {
        manager.Changed -= Refresh;
        if (runManager)
            runManager.Changed -= Refresh;
        construction.Changed -= OnConstructionChanged;
    }

    private void SelectBaseTurret()
    {
        Close();
        construction.Select(baseTurret);
    }

    private void OnConstructionChanged()
    {
        if (!construction.CanAct || construction.IsBuilding || construction.Selected)
            Close();
        Refresh();
    }

    public bool TryToggleAt(Vector2 point)
    {
        if (!construction.CanAct || construction.IsBuilding || !station)
            return false;
        var footprint = station.GetComponent<CBuildFootprint>();
        float radius = footprint ? footprint.Radius : 1;
        if (Vector2.Distance(point, station.transform.position) > radius)
            return false;
        Toggle();
        return true;
    }

    public void Toggle()
    {
        if (IsOpen)
        {
            Close();
            return;
        }
        if (!construction.CanAct)
            return;
        construction.Cancel();
        panel.SetActive(true);
        Refresh();
    }

    public void ShowRunUpgrades()
    {
        showPermanent = false;
        Refresh();
    }

    public void ShowMutations()
    {
        showPermanent = true;
        Refresh();
    }

    private void ArrangeRows()
    {
        int visible = 0;
        bool tabsEnabled = runTab && mutationTab;
        foreach (var row in rows)
        {
            bool show = !tabsEnabled || row.IsPermanent == showPermanent;
            row.gameObject.SetActive(show);
            if (show)
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0, -visible++ * rowSpacing);
        }
        content.sizeDelta = new Vector2(content.sizeDelta.x, visible * rowSpacing);
        if (runTab)
            runTab.GetComponent<CUIFrame>()?.SetStyle(showPermanent ? UIFrameKind.Slot : UIFrameKind.Cyan, Color.white);
        if (mutationTab)
            mutationTab.GetComponent<CUIFrame>()?.SetStyle(showPermanent ? UIFrameKind.Violet : UIFrameKind.Slot, Color.white);
    }

    public void Close()
    {
        if (panel)
            panel.SetActive(false);
    }

    private void Update()
    {
        if (IsOpen && !construction.CanAct)
            Close();
    }

    public void RebuildRows()
    {
        foreach (var old in content.GetComponentsInChildren<ResearchRow>(true))
        {
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
        }
        rows.Clear();
        AddRows(runManager);
        AddRows(manager);
        ArrangeRows();
    }

    private void AddRows(UpgradeManager owner)
    {
        if (!owner)
            return;
        foreach (var definition in owner.Catalog)
        {
            var row = GetComponent<CClone>().Create(rowPrefab, Vector3.zero, Quaternion.identity);
            row.transform.SetParent(content, false);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(0, -rows.Count * rowSpacing);
            row.Bind(owner, definition);
            rows.Add(row);
        }
    }

    private bool RowsMatchCatalog()
    {
        int runCount = runManager ? runManager.Catalog.Count : 0;
        if (rows.Count != runCount + manager.Catalog.Count)
            return false;
        for (int i = 0; i < rows.Count; i++)
        {
            var definition = i < runCount ? runManager.Catalog[i] : manager.Catalog[i - runCount];
            if (rows[i].Definition != definition)
                return false;
        }
        return true;
    }

    private void Refresh()
    {
        if (!manager || !wallet)
            return;
        if (!RowsMatchCatalog())
            RebuildRows();
        summary.text = "기지 강화\n광물 " + wallet.GetBalance(CurrencyType.Iron).ToString("N0")
            + "    돌연변이 " + wallet.GetBalance(CurrencyType.MutationPoints).ToString("N0");
        message.text = showPermanent ? "영구 강화 · 행성 이동 후에도 유지됩니다." : "행성 강화 · 다음 행성으로 이동하면 초기화됩니다.";
        attackMode.interactable = construction.CanAct && manager.Effect(SpartaPlanet.Research.ResearchEffectKind.BaseExplosive) > 0;
        attackMode.GetComponentInChildren<Text>().text = "BASE ATTACK: " + (manager.BaseExplosiveEnabled ? "EXPLOSIVE" : "SINGLE") + " / SWITCH";
        foreach (var row in rows)
            row.Refresh();
        ArrangeRows();
    }
}
