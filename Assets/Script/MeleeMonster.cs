namespace SpartaPlanet.Combat
{
    /// <summary>Normal, heavy and fragment prefabs share melee behavior and supply their own stats.</summary>
    public class MeleeMonster : Monster
    {
        protected override void AttackBase(DefenseBase station, int damage)
        {
            station.TakeDamage(damage);
        }
    }
}
