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
    private readonly List<ResearchRow> rows = new List<ResearchRow>();
    public bool IsOpen => panel && panel.activeSelf;
    public IReadOnlyList<ResearchRow> Rows => rows;

    private void Awake()
    {
        close.onClick.AddListener(Close);
        manageTurret.onClick.AddListener(SelectBaseTurret);
        attackMode.onClick.AddListener(manager.ToggleBaseAttack);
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
        if (IsOpen)
            Close();
        else
        {
            construction.Cancel();
            panel.SetActive(true);
            Refresh();
        }
        return true;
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
        content.sizeDelta = new Vector2(content.sizeDelta.x, rows.Count * 108);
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
            rect.anchoredPosition = new Vector2(0, -rows.Count * 108);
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
        summary.text = "BASE UPGRADES / " + wallet.GetBalance(CurrencyType.Iron) + " MINERALS\n"
            + "MUTATION / " + wallet.GetBalance(CurrencyType.MutationPoints) + " MP";
        message.text = "RUN: resets each planet / MUTATION: permanent. Scroll for more.";
        attackMode.interactable = construction.CanAct && manager.Effect(SpartaPlanet.Research.ResearchEffectKind.BaseExplosive) > 0;
        attackMode.GetComponentInChildren<Text>().text = "BASE ATTACK: " + (manager.BaseExplosiveEnabled ? "EXPLOSIVE" : "SINGLE") + " / SWITCH";
        foreach (var row in rows)
            row.Refresh();
    }
}
