using UnityEngine;
using UnityEngine.Events;

namespace SpartaPlanet.Combat
{
    [DisallowMultipleComponent, RequireComponent(typeof(CHealthBar))]
    public sealed class DefenseBase : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHP = 1000;
        [SerializeField] private int currentHP;
        [SerializeField] private Transform healthFill;
        [SerializeField] private UnityEvent onDestroyed = new UnityEvent();
        private CHealthBar healthBar;
        public event System.Action Destroyed;
        public int CurrentHP => currentHP;
        public int MaxHP => maxHP;
        public bool IsDestroyed => currentHP <= 0;
        private void Awake()
        {
            healthBar = GetComponent<CHealthBar>();
            healthBar.Initialize(healthFill, false);
            RestoreHealth();
        }
        public void RestoreSnapshot(int health)
        {
            currentHP = Mathf.Clamp(health, 0, maxHP);
            RefreshBar();
        }
        public void RestoreHealth()
        {
            currentHP = maxHP;
            RefreshBar();
        }
        public void TakeDamage(int amount)
        {
            if (amount <= 0 || IsDestroyed)
                return;
            currentHP = Mathf.Max(0, currentHP - amount);
            RefreshBar();
            if (IsDestroyed)
            {
                onDestroyed.Invoke();
                Destroyed?.Invoke();
            }
        }
        private void RefreshBar()
        {
            healthBar?.SetHealth(currentHP, maxHP);
        }
    }
}
