using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpartaPlanet.Combat
{
    public enum WeaponKind
    {
        RapidFire, BlastLens, Venom
    }
    [Serializable]
    public sealed class WeaponStack
    {
        public WeaponKind kind;
        [Range(1, 5)] public int grade = 1;
        [Min(0)] public int count;
    }
    [DefaultExecutionOrder(-90), DisallowMultipleComponent]
    public sealed class WeaponInventoryManager : MonoBehaviour
    {
        public const int MaxGrade = 5;
        public static WeaponInventoryManager Instance
        {
            get; private set;
        }
        [SerializeField, Min(2)] private int mergeCount = 3;
        [SerializeField] private List<WeaponStack> items = new List<WeaponStack>();
        public int MergeCount => Mathf.Max(2, mergeCount);
        public event Action Changed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Instance = null;
        private void Awake()
        {
            Instance = this;
        }
        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
        public void ResetForStage()
        {
            items.Clear();
            Changed?.Invoke();
        }
        private static bool Valid(WeaponKind kind, int grade) => Enum.IsDefined(typeof(WeaponKind), kind) && grade >= 1 && grade <= MaxGrade;
        private WeaponStack Stack(WeaponKind kind, int grade) => items.Find(x => x.kind == kind && x.grade == grade);
        public int Count(WeaponKind kind, int grade) => Stack(kind, grade)?.count ?? 0;
        private void Change(WeaponKind kind, int grade, int delta)
        {
            var stack = Stack(kind, grade);
            if (stack == null)
            {
                stack = new WeaponStack { kind = kind, grade = grade };
                items.Add(stack);
            }
            stack.count += delta;
        }
        public bool Add(WeaponKind kind, int grade)
        {
            if (!Valid(kind, grade) || Count(kind, grade) == int.MaxValue)
                return false;
            Change(kind, grade, 1);
            Changed?.Invoke();
            return true;
        }
        public bool CanMerge(WeaponKind kind, int grade) => Valid(kind, grade) && grade < MaxGrade && Count(kind, grade) >= MergeCount && Count(kind, grade + 1) < int.MaxValue;
        public bool TryMerge(WeaponKind kind, int grade)
        {
            if (!CanMerge(kind, grade))
                return false;
            Change(kind, grade, -MergeCount);
            Change(kind, grade + 1, 1);
            Changed?.Invoke();
            return true;
        }
        public bool TryEquip(CWeaponSlot slot, int index, WeaponKind kind, int grade)
        {
            if (!slot || index < 0 || index >= CWeaponSlot.Capacity || !Valid(kind, grade) || !slot.Accepts(kind) || Count(kind, grade) < 1)
                return false;
            var old = slot.Get(index);
            if (old.equipped && old.kind == kind && old.grade == grade)
                return false;
            if (old.equipped && Count(old.kind, old.grade) == int.MaxValue)
                return false;
            Change(kind, grade, -1);
            if (old.equipped)
                Change(old.kind, old.grade, 1);
            slot.SetEquipment(index, true, kind, grade);
            Changed?.Invoke();
            return true;
        }
        public bool TryUnequip(CWeaponSlot slot, int index)
        {
            if (!slot || index < 0 || index >= CWeaponSlot.Capacity)
                return false;
            var old = slot.Get(index);
            if (!old.equipped || Count(old.kind, old.grade) == int.MaxValue)
                return false;
            Change(old.kind, old.grade, 1);
            slot.SetEquipment(index, false, old.kind, old.grade);
            Changed?.Invoke();
            return true;
        }
        public static string Name(WeaponKind kind) => kind == WeaponKind.RapidFire ? "Rapid Fire" : kind == WeaponKind.BlastLens ? "Blast Lens" : "Venom";
        public static string Effect(WeaponKind kind, int grade)
            => kind == WeaponKind.RapidFire ? "+" + (25 * grade) + "% fire rate" : kind == WeaponKind.BlastLens ? "+" + (25 * grade) + "% blast radius" : (2 * grade) + " damage/sec for 3s";
        public static Color ColorOf(WeaponKind kind) => kind == WeaponKind.RapidFire ? new Color(.3f, .85f, 1) : kind == WeaponKind.BlastLens ? new Color(1, .6f, .2f) : new Color(.5f, 1, .35f);
    }
}
