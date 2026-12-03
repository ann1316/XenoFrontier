using System;
using UnityEngine;

namespace SpartaPlanet.Research
{
    public enum ResearchEffectKind
    {
        MiningSpeed = 0, BaseRange = 1, BaseFireRate = 2, BaseDamage = 3,
        UnlockSlowTurret = 4, BaseExplosive = 5,
        AdditionalProjectileDamage = 6, ResearchSpecimenReward = 7, AllTurretDamage = 8, AllTurretFireRate = 9
    }
    [Serializable]
    public struct ResearchEffect
    {
        public ResearchEffectKind kind;
        [Min(0)] public float amountPerLevel;
    }

    [CreateAssetMenu(menuName = "SpartaPlanet/Research", fileName = "NewResearch")]
    public sealed class ResearchDefinition : ScriptableObject
    {
        [Tooltip("Permanent save identity. Keep this unchanged when renaming the research.")]
        public string id;
        public string displayName;
        [TextArea] public string description;
        [Tooltip("0 = unlimited repeat research, 1 = unique research.")]
        [Min(0)] public int maxLevel;
        [Min(1)] public int initialCost = 10;
        [Min(0)] public int costPerLevel = 5;
        [Tooltip("Sum of purchased repeat-research levels required before purchasing.")]
        [Min(0)] public int requiredRepeatLevels;
        public ResearchEffect[] effects = Array.Empty<ResearchEffect>();
        public bool IsUnique => maxLevel == 1;
        public int Cost(int level) => (int)Math.Min(int.MaxValue, (long)Math.Max(1, initialCost) + (long)Math.Max(0, costPerLevel) * Math.Max(0, level));
        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id))
                id = Guid.NewGuid().ToString("N");
            maxLevel = Mathf.Max(0, maxLevel);
            initialCost = Mathf.Max(1, initialCost);
            costPerLevel = Mathf.Max(0, costPerLevel);
            requiredRepeatLevels = Mathf.Max(0, requiredRepeatLevels);
        }
    }
}
