using UnityEngine;

namespace SpartaPlanet.Combat
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CClone))]
    public sealed class MonsterBeacon : MonoBehaviour
    {
        [SerializeField] private DefenseBase targetBase;
        [SerializeField] private Monster[] monsterPrefabs;
        [SerializeField, Min(0.1f)] private float spawnInterval = 5f;
        [SerializeField, Min(1)] private int maxAlive = 40;
        private CClone cloning;
        private float timer;
        private int nextType;
        public event System.Action<Monster> Spawned;
        public float SpawnInterval => spawnInterval;
        private void Awake() => cloning = GetComponent<CClone>();
        private void OnEnable() { timer = 0; nextType = 0; }
        private void Update()
        {
            if (!targetBase || targetBase.IsDestroyed) return;
            timer += Time.deltaTime;
            if (timer < spawnInterval) return;
            timer -= spawnInterval;
            SpawnNext();
        }
        public Monster SpawnNext()
        {
            if (!targetBase || targetBase.IsDestroyed || monsterPrefabs == null || monsterPrefabs.Length == 0 || Monster.Active.Count >= maxAlive) return null;
            var prefab = monsterPrefabs[nextType % monsterPrefabs.Length];
            if (!prefab) return null;
            nextType++;
            var instance = cloning.Create(prefab, transform.position, Quaternion.identity);
            instance.Initialize(targetBase);
            Spawned?.Invoke(instance);
            return instance;
        }
    }
}
