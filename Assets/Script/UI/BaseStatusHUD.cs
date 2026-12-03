using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class BaseStatusHUD : MonoBehaviour
{
    [SerializeField] private DefenseBase station;
    [SerializeField] private Text health;
    [SerializeField] private Image healthFill;
    [SerializeField] private ResourceCollector collector;
    [SerializeField] private RunUpgradeManager upgrades;
    [SerializeField] private Text miningSpeed, damageMultiplier, fireRateMultiplier;
    private int previousHealth = -1;

    private void Update()
    {
        if (!station)
            return;
        if (previousHealth != station.CurrentHP)
        {
            previousHealth = station.CurrentHP;
            health.text = "기지  " + station.CurrentHP.ToString("N0") + " / " + station.MaxHP.ToString("N0");
            healthFill.fillAmount = station.CurrentHP / (float)station.MaxHP;
        }
        if (miningSpeed && collector)
            miningSpeed.text = "채굴 속도  " + collector.Interval.ToString("0.00") + "초 / 주기";
        if (damageMultiplier)
            damageMultiplier.text = "포탑 추가 공격력  +" + (((upgrades ? upgrades.DamageMultiplier : 1f) - 1f) * 100f).ToString("0.#") + "%";
        if (fireRateMultiplier)
            fireRateMultiplier.text = "포탑 추가 공격속도  +" + (((upgrades ? upgrades.FireRateMultiplier : 1f) - 1f) * 100f).ToString("0.#") + "%";
    }
}
