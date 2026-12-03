using SpartaPlanet.Combat;
using UnityEngine;

/// <summary>Stationary structure presentation. Never changes collision, damage, cooldowns or root transforms.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(CSpriteAnimation))]
public sealed class CStructureVisual : MonoBehaviour
{
    [Header("Art-space settings")]
    [SerializeField] private Vector2 muzzleOffset = new Vector2(-0.45f, 0.25f);
    [SerializeField] private bool mirrorToTarget = true;
    [SerializeField, Min(0.05f)] private float pulseInterval = 0.65f;
    [SerializeField] private Color offlineTint = new Color(0.4f, 0.45f, 0.5f, 1f);

    private CSpriteAnimation animationPlayer;
    private BaseTurret turret;
    private DefenseBase station;
    private MonsterBeacon beacon;
    private int previousHealth;
    private float nextPulse;
    public CSpriteAnimation Animation => animationPlayer ? animationPlayer : GetComponent<CSpriteAnimation>();
    public bool IsReady => Animation && Animation.Renderer;

    public Vector3 MuzzlePosition
    {
        get
        {
            if (!IsReady)
                return transform.position;
            Vector3 offset = muzzleOffset;
            if (Animation.Renderer.flipX)
                offset.x = -offset.x;
            return Animation.Renderer.transform.TransformPoint(offset);
        }
    }

    private void Awake()
    {
        animationPlayer = GetComponent<CSpriteAnimation>();
        turret = GetComponent<BaseTurret>();
        station = GetComponent<DefenseBase>();
        beacon = GetComponent<MonsterBeacon>();
    }

    private void OnEnable()
    {
        nextPulse = 0f;
        previousHealth = station ? station.CurrentHP : 0;
        if (beacon)
            beacon.Spawned += OnMonsterSpawned;
    }

    private void OnDisable()
    {
        if (beacon)
            beacon.Spawned -= OnMonsterSpawned;
    }

    private void OnMonsterSpawned(Monster monster)
    {
        if (IsReady)
            Animation.PlayAction(Mathf.Min(0.65f, beacon.SpawnInterval * 0.8f));
    }

    private void Update()
    {
        if (!IsReady)
            return;
        bool operational = beacon ? beacon.isActiveAndEnabled
            : turret ? turret.isActiveAndEnabled && turret.CanOperate : station && !station.IsDestroyed;
        if (SaveManager.Instance && SaveManager.Instance.IsRestoring)
            operational = false;
        if (animationPlayer.enabled != operational)
            animationPlayer.enabled = operational;
        animationPlayer.Renderer.color = operational ? Color.white : offlineTint;
        if (station)
        {
            if (operational && station.CurrentHP < previousHealth)
                animationPlayer.PlayAction(0.4f);
            previousHealth = station.CurrentHP;
        }
    }

    public void Aim(Vector2 direction)
    {
        if (mirrorToTarget && IsReady)
            Animation.SetFacing(direction);
    }

    public void PlayShot(float interval)
    {
        if (IsReady)
            Animation.PlayAction(Mathf.Min(0.32f, Mathf.Max(0.02f, interval * 0.9f)));
    }

    public void PlayPulse()
    {
        if (!IsReady || Time.time < nextPulse)
            return;
        nextPulse = Time.time + pulseInterval;
        Animation.PlayAction(0.45f);
    }
}
