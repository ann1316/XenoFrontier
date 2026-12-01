using UnityEngine;
using UnityEngine.Events;

namespace SpartaPlanet.Combat
{
    [DisallowMultipleComponent]
    public sealed class DefenseBase : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHP = 1000;
        [SerializeField] private int currentHP;
        [SerializeField] private Transform healthFill;
        [SerializeField] private UnityEvent onDestroyed = new UnityEvent();
        public int CurrentHP => currentHP;
        public int MaxHP => maxHP;
        public bool IsDestroyed => currentHP <= 0;
        public void RestoreSnapshot(int health) { currentHP = Mathf.Clamp(health, 0, maxHP); RefreshBar(); }
        public void RestoreHealth(){currentHP=maxHP;RefreshBar();} private void Awake() { currentHP = maxHP; RefreshBar(); }
        public void TakeDamage(int amount)
        {
            if (amount <= 0 || IsDestroyed) return;
            currentHP = Mathf.Max(0, currentHP - amount);
            RefreshBar();
            if (IsDestroyed) onDestroyed.Invoke();
        }
        private void RefreshBar()
        {
            if (!healthFill) return;
            float ratio = (float)currentHP / maxHP;
            healthFill.localScale = new Vector3(ratio, 1, 1);
            healthFill.localPosition = new Vector3((ratio - 1) * 0.5f, 0, 0);
        }
    }
}
