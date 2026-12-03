using SpartaPlanet.Combat;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CDamageOverTime : MonoBehaviour
{
    private Monster victim;
    private int tickDamage;
    private float expiresAt, nextTick;
    public bool IsPoisoned => tickDamage > 0;
    public Vector3 CaptureProgress() => new Vector3(tickDamage, Mathf.Max(0, expiresAt - Time.time), Mathf.Max(0, nextTick - Time.time));
    public void RestoreProgress(Vector3 state)
    {
        tickDamage = Mathf.Max(0, Mathf.RoundToInt(state.x));
        expiresAt = Time.time + Mathf.Max(0, state.y);
        nextTick = Time.time + Mathf.Max(0, state.z);
    }
    public void Clear()
    {
        tickDamage = 0;
        expiresAt = nextTick = 0;
    }
    private void OnDisable() => Clear();
    private void Awake() => victim = GetComponent<Monster>();
    public void Apply(int damage)
    {
        if (damage <= 0 || !victim || victim.IsDead)
            return;
        // Repeated hits refresh duration, retain the stronger poison and never multiply stacks.
        if (tickDamage == 0)
            nextTick = Time.time + 1;
        tickDamage = Mathf.Max(tickDamage, damage);
        expiresAt = Time.time + 3;
    }
    private void Update()
    {
        if (tickDamage == 0 || !victim || victim.IsDead)
            return;
        if (victim.TargetBase && victim.TargetBase.IsDestroyed)
        {
            tickDamage = 0;
            return;
        }
        while (nextTick <= Time.time && nextTick <= expiresAt + .0001f)
        {
            nextTick += 1;
            victim.TakeDamage(tickDamage);
            if (victim.IsDead)
                return;
        }
        if (Time.time >= expiresAt)
            tickDamage = 0;
    }
}
