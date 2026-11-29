using UnityEngine;

namespace SpartaPlanet.Combat
{
    public sealed class TurretBullet : MonoBehaviour
    {
        private Monster target;
        private DefenseBase source;
        private int damage;
        private float speed;
        private float age;
        private bool launched;
        private bool hit;
        public void Launch(Monster victim, int amount, float moveSpeed, DefenseBase owner)
        {
            target = victim; source = owner; damage = Mathf.Max(1, amount); speed = Mathf.Max(0.1f, moveSpeed); launched = true;
        }
        private void Update()
        {
            if (!launched || hit) return;
            age += Time.deltaTime;
            if (!source || source.IsDestroyed || !target || target.IsDead || !target.isActiveAndEnabled || age > 8f)
            { Destroy(gameObject); return; }
            Vector2 next = Vector2.MoveTowards(transform.position, target.transform.position, speed * Time.deltaTime);
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            if ((next - (Vector2)target.transform.position).sqrMagnitude > 0.01f) return;
            hit = true;
            target.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
