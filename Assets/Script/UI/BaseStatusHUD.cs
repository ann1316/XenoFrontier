using SpartaPlanet.Combat;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class BaseStatusHUD : MonoBehaviour
{
    [SerializeField] private DefenseBase station;
    [SerializeField] private Text health;
    [SerializeField] private Image healthFill;
    private int previousHealth = -1;

    private void Update()
    {
        if (!station || previousHealth == station.CurrentHP)
            return;
        previousHealth = station.CurrentHP;
        health.text = "기지  " + station.CurrentHP.ToString("N0") + " / " + station.MaxHP.ToString("N0");
        healthFill.fillAmount = station.CurrentHP / (float)station.MaxHP;
    }
}
