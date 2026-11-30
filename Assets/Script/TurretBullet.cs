using UnityEngine;
using System.Collections.Generic;

namespace SpartaPlanet.Combat
{
    [RequireComponent(typeof(CPooledObject))] public sealed class TurretBullet : MonoBehaviour
    {
        private Monster target; private int targetVersion;
        private DefenseBase source;
        private int damage;
        private float speed;
        private float age;
        private bool launched;
        private bool hit;
        private TurretKind kind;
        private float blastRadius,chainRange,chainMultiplier;
        private int remainingTargets=1,poisonDamage;
        // A reused Monster reference represents a different spawn, so track both values.
        private readonly HashSet<(Monster,int)> visited=new HashSet<(Monster,int)>();
        private void OnEnable()=>ResetState();
        private void OnDisable()=>ResetState();
        private void ResetState()
        {
            target=null;source=null;targetVersion=0;age=0;damage=0;speed=0;launched=false;hit=false;
            kind=TurretKind.Basic;blastRadius=chainRange=0;chainMultiplier=1;remainingTargets=1;poisonDamage=0;visited.Clear();
        }
        public void Configure(TurretKind attackKind,float radius,float bounceRange,int targets,float multiplier,int poison)
        {
            kind=attackKind;blastRadius=radius;chainRange=bounceRange;remainingTargets=Mathf.Max(1,targets);
            chainMultiplier=Mathf.Max(1,multiplier);poisonDamage=poison;
            var sr=GetComponentInChildren<SpriteRenderer>();
            if(sr)sr.color=kind==TurretKind.Explosive ? new Color(1,.55f,.15f) : kind==TurretKind.Chain ? new Color(.75f,.4f,1) : Color.yellow;
        }
        public void Launch(Monster victim, int amount, float moveSpeed, DefenseBase owner)
        {
            target = victim; targetVersion=victim?victim.SpawnVersion:0; source = owner; damage = Mathf.Max(1, amount); speed = Mathf.Max(0.1f, moveSpeed); launched = true;
        }
        private void Update()
        {
            if (!launched || hit) return;
            age += Time.deltaTime;
            if (!source || source.IsDestroyed || !target || target.IsDead || !target.isActiveAndEnabled || target.SpawnVersion!=targetVersion || age > 8f)
            { CPooledObject.Release(gameObject); return; }
            Vector2 next = Vector2.MoveTowards(transform.position, target.transform.position, speed * Time.deltaTime);
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            if ((next - (Vector2)target.transform.position).sqrMagnitude > 0.01f) return;
            Vector2 impact=target.transform.position;
            if(kind==TurretKind.Explosive)
            {
                // Snapshot before lethal hits can remove monsters or spawn fragments.
                var victims=new List<Monster>(Monster.Active);
                foreach(var victim in victims)
                    if(victim && !victim.IsDead && Vector2.Distance(impact,victim.transform.position)<=blastRadius)ApplyHit(victim);
                hit=true;CPooledObject.Release(gameObject);return;
            }
            visited.Add((target,targetVersion));ApplyHit(target);remainingTargets--;
            if(kind==TurretKind.Chain && remainingTargets>0)
            {
                Monster nextTarget=null;float closest=chainRange;
                foreach(var candidate in Monster.Active)
                {
                    if(!candidate || candidate.IsDead || !candidate.isActiveAndEnabled || visited.Contains((candidate,candidate.SpawnVersion)))continue;
                    float distance=Vector2.Distance(impact,candidate.transform.position);
                    if(distance<=closest){closest=distance;nextTarget=candidate;}
                }
                if(nextTarget){target=nextTarget;targetVersion=nextTarget.SpawnVersion;damage=Mathf.CeilToInt(damage*chainMultiplier);return;}
            }
            hit = true;CPooledObject.Release(gameObject);
        }
        private void ApplyHit(Monster victim)
        {
            victim.TakeDamage(damage);
            if(poisonDamage>0 && !victim.IsDead)victim.GetComponent<CDamageOverTime>().Apply(poisonDamage);
        }
    }
}
