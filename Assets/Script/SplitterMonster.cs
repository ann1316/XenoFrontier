using UnityEngine;

namespace SpartaPlanet.Combat
{
    public sealed class SplitterMonster : MeleeMonster
    {
        [SerializeField] private Monster fragmentPrefab;
        public Monster FragmentPrefab => fragmentPrefab;

        protected override void OnDeath()
        {
            if (IsFragment || !fragmentPrefab || !TargetBase || TargetBase.IsDestroyed)
                return;

            Vector2 direction = (Vector2)TargetBase.transform.position - (Vector2)transform.position;
            if (direction.sqrMagnitude < 0.001f)
                direction = Vector2.up;

            Vector2 side = new Vector2(-direction.y, direction.x).normalized * 0.3f;
            SpawnChild(fragmentPrefab, transform.position - (Vector3)side);
            SpawnChild(fragmentPrefab, transform.position + (Vector3)side);
        }
    }
}
