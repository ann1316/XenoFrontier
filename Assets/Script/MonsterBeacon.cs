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
        private Vector2[] route; private int difficulty = 1; private CClone cloning;
        private float timer;
        private int nextType;
        public event System.Action<Monster> Spawned;
        public float SpawnInterval => spawnInterval;
        public float Elapsed => timer;
        public int NextType => nextType;
        public System.Collections.Generic.IReadOnlyList<Monster> MonsterPrefabs => monsterPrefabs;
        public void ApplyStageLevel(int level, int beaconCount)
        {
            float progress = spawnInterval > 0 ? timer / spawnInterval : 0;
            difficulty = Mathf.Max(1, level);
            var stages = SpartaPlanet.World.StageManager.Instance;
            float multiplier = stages ? stages.SpawnRateMultiplier : 1f + .08f * (difficulty - 1);
            spawnInterval = Mathf.Max(.1f, Mathf.Max(1, beaconCount) * 5f / multiplier);
            maxAlive = Mathf.Clamp(30 + difficulty * 3, 30, 90);
            timer = Mathf.Clamp01(progress) * spawnInterval;
        }
        public void RestoreProgress(float seconds, int next)
        {
            timer = Mathf.Clamp(seconds, 0, spawnInterval);
            nextType = Mathf.Max(0, next);
        }
        private void Awake() => cloning = GetComponent<CClone>();
        private void OnEnable()
        {
            timer = 0;
            nextType = 0;
        }
        private void Update()
        {
            if (!targetBase || targetBase.IsDestroyed || (SaveManager.Instance && SaveManager.Instance.IsRestoring))
                return;
            timer += Time.deltaTime;
            if (timer < spawnInterval)
                return;
            timer -= spawnInterval;
            SpawnNext();
        }
        public void Configure(DefenseBase station, Vector2[] points, int stage, int beaconCount, int index)
        {
            targetBase = station;
            route = points;
            difficulty = stage;
            ApplyStageLevel(stage, beaconCount);
            timer = spawnInterval * (index / (float)beaconCount);
            nextType = index;
        }
        public Monster SpawnNext()
        {
            if (!targetBase || targetBase.IsDestroyed || monsterPrefabs == null || monsterPrefabs.Length == 0 || Monster.Active.Count >= maxAlive)
                return null;
            var prefab = monsterPrefabs[nextType % monsterPrefabs.Length];
            if (!prefab)
                return null;
            nextType++;
            var instance = cloning.Create(prefab, transform.position, Quaternion.identity);
            instance.Initialize(targetBase);
            if (route != null)
                instance.ConfigureRoute(route, difficulty);
            Spawned?.Invoke(instance);
            return instance;
        }
    }
}
