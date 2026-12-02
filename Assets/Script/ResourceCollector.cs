using SpartaPlanet.Combat;
using SpartaPlanet.World;
using UnityEngine;

namespace SpartaPlanet.Economy
{
    [DisallowMultipleComponent, RequireComponent(typeof(CReward))]
    public sealed class ResourceCollector : MonoBehaviour
    {
        [SerializeField] private DefenseBase targetBase;
        [SerializeField, Min(.1f)] private float productionInterval = 3f;
        private CReward reward;
        private CStagePointReward stageReward;
        private float elapsed;

        public float Interval => Mathf.Max(.1f, productionInterval
            / (RunUpgradeManager.Instance ? RunUpgradeManager.Instance.MiningSpeedMultiplier : 1f));
        public float Progress => Mathf.Clamp01(elapsed / Interval);
        public float Elapsed => elapsed;
        public bool IsProducing => isActiveAndEnabled && targetBase && !targetBase.IsDestroyed;

        private void Awake()
        {
            reward = GetComponent<CReward>();
            stageReward = GetComponent<CStagePointReward>();
        }

        public void RestoreProgress(float seconds) => elapsed = Mathf.Clamp(seconds, 0, Interval);
        public void ResetForStage() => elapsed = 0;

        public bool Produce()
        {
            float multiplier = StageManager.Instance ? StageManager.Instance.MiningMultiplier : 1f;
            if (!reward.Grant(multiplier))
                return false;
            if (stageReward)
                stageReward.Grant(reward.LastGrantedAmount);
            return true;
        }

        private void Update()
        {
            if (!IsProducing)
                return;
            elapsed += Time.deltaTime;
            float interval = Interval;
            while (elapsed >= interval)
            {
                elapsed -= interval;
                Produce();
            }
        }
    }
}
