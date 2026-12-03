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
    private OfflineProgressResult shownResult;
    public bool IsOpen => panel && panel.activeSelf;

    private void Awake()
    {
        panel.SetActive(false);
        close.onClick.AddListener(Close);
    }

    private void OnEnable() => manager.Settled += Show;
    private void OnDestroy() => close.onClick.RemoveListener(Close);
    private void Start() => Show();

    private void Update()
    {
        if (manager.LastResult != shownResult)
            Show();
        if (!power || Time.unscaledTime < nextPowerRefresh)
            return;
        nextPowerRefresh = Time.unscaledTime + .5f;
        double value = manager.CombatPower;
        double required = manager.CurrentRequiredPower;
        power.text = "전투력 " + value.ToString("N1") + "   오프라인 "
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
        if (GameFlowManager.Instance && !GameFlowManager.Instance.IsPlaying)
            return;
        if (result == null || result.elapsedSeconds < manager.Settings.resultPopupSeconds || IsOpen)
            return;
        summary.text = "자동 탐사시간: " + Duration(result.elapsedSeconds)
            + " / 보상 인정시간: " + Duration(result.acceptedSeconds)
            + (result.capped ? " (보상 누적한도)" : "")
            + "\n스테이지 " + result.startLevel + "  ->  " + result.endLevel
            + "\n광물  +" + result.minerals.ToString("N0")
            + "\n연구표본 +" + result.researchSpecimens.ToString("N0");
        previousTimeScale = Time.timeScale;
        shownResult = result;
        if (GameFlowManager.Instance)
            GameFlowManager.Instance.SetOverlayPaused(true);
        else
            Time.timeScale = 0;
        panel.SetActive(true);
    }

    public void Close()
    {
        if (!IsOpen)
            return;
        panel.SetActive(false);
        if (GameFlowManager.Instance)
            GameFlowManager.Instance.SetOverlayPaused(false);
        else
            Time.timeScale = previousTimeScale;
    }

    private static string Duration(double seconds)
    {
        var span = TimeSpan.FromSeconds(Math.Min(seconds, TimeSpan.MaxValue.TotalSeconds / 2));
        return ((long)span.TotalHours) + "h " + span.Minutes + "m " + span.Seconds + "s";
    }
}
