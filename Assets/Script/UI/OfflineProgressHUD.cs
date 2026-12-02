using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Scene-authored receipt. Rewards have already been committed before it opens.</summary>
public sealed class OfflineProgressHUD : MonoBehaviour
{
    [SerializeField] private OfflineProgressManager manager;
    [SerializeField] private GameObject panel;
    [SerializeField] private Text summary;
    [SerializeField] private Text power;
    [SerializeField] private Button close;
    private float previousTimeScale;
    private float nextPowerRefresh;
    public bool IsOpen => panel && panel.activeSelf;

    private void Awake()
    {
        panel.SetActive(false);
        close.onClick.AddListener(Close);
    }

    private void OnEnable() => manager.Settled += Show;
    private void Start() => Show();

    private void Update()
    {
        if (!power || Time.unscaledTime < nextPowerRefresh)
            return;
        nextPowerRefresh = Time.unscaledTime + .5f;
        double value = manager.CombatPower;
        double required = manager.CurrentRequiredPower;
        power.text = "COMBAT POWER  " + value.ToString("N1")
            + "\nRequired  " + required.ToString("N1") + " / Offline "
            + (100 * OfflineProgressSettings.Efficiency(value / required)).ToString("0") + "%";
    }

    private void OnDisable()
    {
        manager.Settled -= Show;
        Close();
    }

    private void Show()
    {
        var result = manager.LastResult;
        if (result == null || result.elapsedSeconds < manager.Settings.resultPopupSeconds || IsOpen)
            return;

        string reason = result.reason switch
        {
            OfflineStopReason.DefenseLimit => "Defense limit reached. Upgrade turrets to progress further.",
            OfflineStopReason.BaseDestroyed => "Base was destroyed. No offline progress.",
            OfflineStopReason.LegacySave => "Offline tracking starts with this save.",
            OfflineStopReason.InvalidClock => "Saved time was invalid. A new checkpoint was created.",
            OfflineStopReason.ClockRollback => "Clock moved backwards. No offline rewards.",
            _ => "Offline progress complete."
        };
        summary.text = "Away: " + Duration(result.elapsedSeconds)
            + " / Counted: " + Duration(result.acceptedSeconds)
            + (result.capped ? " (time cap)" : "")
            + "\nProgressed: " + Duration(result.progressedSeconds)
            + "\n\nCombat power: " + result.combatPower.ToString("N1")
            + "\nSTAGE " + result.startLevel + "  ->  " + result.endLevel
            + "\nMinerals  +" + result.minerals.ToString("N0")
            + "\nSupply Points  +" + result.supplyPoints.ToString("N0")
            + "\n\n" + reason + "\nRewards saved automatically.";
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0;
        panel.SetActive(true);
    }

    public void Close()
    {
        if (!IsOpen)
            return;
        panel.SetActive(false);
        Time.timeScale = previousTimeScale;
    }

    private static string Duration(double seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Min(seconds, TimeSpan.MaxValue.TotalSeconds / 2));
        return ((long)span.TotalHours) + "h " + span.Minutes + "m " + span.Seconds + "s";
    }
}
