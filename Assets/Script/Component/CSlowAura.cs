using SpartaPlanet.Combat;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CSlowAura : MonoBehaviour
{
    [SerializeField, Min(.1f)] private float radius = 3;
    [SerializeField, Range(0, .9f)] private float reduction = .35f;
    [SerializeField] private SpriteRenderer rangeVisual;
    private BaseTurret turret;
    private CStructureVisual structureVisual;
    private float nextPulse;
    public float Radius => PreviewRadius(turret ? turret.Grade : 1, turret ? turret.Level : 1);
    public float Reduction => reduction;
    public float PreviewRadius(int grade, int level) => (radius + .15f * Mathf.Max(0, level - 1)) * (1 + .15f * Mathf.Max(0, grade - 1));
    private void Awake()
    {
        turret = GetComponent<BaseTurret>();
        structureVisual = GetComponent<CStructureVisual>();
    }
    private void OnEnable() => nextPulse = 0;
    private void Update()
    {
        bool active = turret && turret.isActiveAndEnabled && turret.CanOperate;
        if (rangeVisual)
        {
            rangeVisual.enabled = active;
            rangeVisual.transform.localScale = Vector3.one * Radius * 2 / Mathf.Max(.01f, transform.lossyScale.x);
        }
        if (!active || Time.time < nextPulse)
            return;
        nextPulse = Time.time + .1f;
        bool affected = false;
        foreach (var monster in Monster.Active)
        {
            if (!monster || monster.IsDead || ((Vector2)(monster.transform.position - transform.position)).sqrMagnitude > Radius * Radius)
                continue;
            monster.GetComponent<CSlowEffect>().Apply(reduction, .15f);
            affected = true;
        }
        if (affected && structureVisual)
            structureVisual.PlayPulse();
    }
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
