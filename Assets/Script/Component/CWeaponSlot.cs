using SpartaPlanet.Combat;
using UnityEngine;
using System;

[DisallowMultipleComponent]
public sealed class CWeaponSlot : MonoBehaviour
{
    [Serializable]
    public sealed class Slot
    {
        public bool equipped;
        public WeaponKind kind;
        [Range(1, 5)] public int grade = 1;
    }
    [SerializeField] private Slot[] slots = { new Slot(), new Slot(), new Slot() };
    public const int Capacity = 3;
    public Slot Get(int index) => slots[index];
    public void Clear()
    {
        foreach (var slot in slots)
        {
            slot.equipped = false;
            slot.grade = 1;
            slot.kind = default;
        }
    }
    private int Grades(WeaponKind kind)
    {
        int sum = 0;
        foreach (var slot in slots)
            if (slot.equipped && slot.kind == kind)
                sum += slot.grade;
        return sum;
    }
    public float FireRateMultiplier => 1 + .25f * Grades(WeaponKind.RapidFire);
    public float BlastMultiplier => 1 + .25f * Grades(WeaponKind.BlastLens);
    public int PoisonDamage => 2 * Grades(WeaponKind.Venom);
    public bool Accepts(WeaponKind value) => GetComponent<BaseTurret>() && GetComponent<BaseTurret>().Kind != TurretKind.Slow && (value != WeaponKind.BlastLens || GetComponent<BaseTurret>().Kind == TurretKind.Explosive);
    // Ownership changes are performed by WeaponInventoryManager, including returning the old item.
    internal void SetEquipment(int index, bool equipped, WeaponKind value, int tier)
    {
        var slot = slots[index];
        slot.equipped = equipped;
        slot.kind = value;
        slot.grade = Mathf.Clamp(tier, 1, WeaponInventoryManager.MaxGrade);
    }
}
