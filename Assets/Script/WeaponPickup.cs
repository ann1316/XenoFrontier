using UnityEngine;

namespace SpartaPlanet.Combat
{
    [RequireComponent(typeof(CTransform))]
    public sealed class WeaponPickup : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer icon;
        [SerializeField, Min(.1f)] private float autoCollectDelay = .8f;
        private WeaponInventoryManager inventory;
        private WeaponKind kind;
        private int grade;
        private float elapsed;
        private bool collected;
        private CTransform movement;
        private void Awake() => movement = GetComponent<CTransform>();
        private void FixedUpdate() => movement.Rotate(90);
        public void Initialize(WeaponKind value, int tier, WeaponInventoryManager owner)
        {
            kind = value;
            grade = tier;
            inventory = owner;
            if (icon)
                icon.color = WeaponInventoryManager.ColorOf(value);
        }
        private void Update()
        {
            if (collected)
                return;
            elapsed += Time.deltaTime;
            if (elapsed < autoCollectDelay)
                return;
            collected = true;
            if (inventory)
                inventory.Add(kind, grade);
            Destroy(gameObject);
        }
    }
}
