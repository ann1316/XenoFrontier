using SpartaPlanet.Combat;
using UnityEngine;

namespace SpartaPlanet.Economy
{
    [DisallowMultipleComponent, RequireComponent(typeof(CReward))]
    public sealed class ResourceCollector : MonoBehaviour
    {
        [SerializeField] private DefenseBase targetBase;
        [SerializeField, Min(.1f)] private float productionInterval = 3f;
        private CReward reward;
        private float elapsed;
        public float Interval => productionInterval;
        public float Progress => Mathf.Clamp01(elapsed / Mathf.Max(.1f, productionInterval));
        public bool IsProducing => isActiveAndEnabled && targetBase && !targetBase.IsDestroyed;
        public void ResetForStage(){elapsed=0;} private void Awake() => reward = GetComponent<CReward>();
        private void Update()
        {
            if (!IsProducing) return;
            elapsed += Time.deltaTime;
            float interval = Mathf.Max(.1f, productionInterval);
            while (elapsed >= interval)
            {
                elapsed -= interval;
                reward.Grant();
            }
        }
    }
}
