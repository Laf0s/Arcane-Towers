using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    // Спільний сервіс пошуку цілей без алокацій пам'яті для веж, юнітів та снарядів (SRP / DRY / DIP)
    public static class TargetScanner
    {
        private static readonly Collider[] sharedSplashBuffer = new Collider[128];

        public static Health FindBestTarget(
            Vector3 origin,
            float scanRadius,
            float maxFlatDistance,
            Team attackerTeam,
            string attackerTag,
            UnitTargetType targetFilter,
            bool prioritizeDefensiveBuildings,
            Collider[] buffer)
        {
            if (buffer == null || buffer.Length == 0) return null;

            int count = Physics.OverlapSphereNonAlloc(origin, scanRadius, buffer);
            float bestScore = float.MaxValue;
            Health bestTarget = null;
            Vector2 originFlat = new Vector2(origin.x, origin.z);
            bool hasSpecificTag = !string.IsNullOrEmpty(attackerTag) && attackerTag != "Untagged";

            for (int i = 0; i < count; i++)
            {
                Collider col = buffer[i];
                if (col == null) continue;

                Health candidate = col.GetComponentInParent<Health>();
                if (candidate == null || candidate.IsDead || !candidate.gameObject.activeInHierarchy) continue;
                if (candidate.team == attackerTeam) continue;

                if (hasSpecificTag && (col.CompareTag(attackerTag) || col.transform.root.CompareTag(attackerTag)))
                {
                    continue;
                }

                if (targetFilter == UnitTargetType.BuildingsOnly && !candidate.isBuilding) continue;
                if (targetFilter == UnitTargetType.GroundOnly && candidate.isFlying) continue;

                Vector2 candFlat = new Vector2(candidate.transform.position.x, candidate.transform.position.z);
                float flatDist = Vector2.Distance(originFlat, candFlat);
                if (flatDist > maxFlatDistance) continue;

                float score = flatDist;
                if (prioritizeDefensiveBuildings && candidate.isBuilding && !candidate.isTower)
                {
                    score -= 1.2f;
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = candidate;
                }
            }

            return bestTarget;
        }

        public static void ApplyAreaDamage(
            Vector3 center,
            float radius,
            float damage,
            Team attackerTeam,
            UnitTargetType targetFilter = UnitTargetType.All)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, sharedSplashBuffer);
            HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();

            for (int i = 0; i < count; i++)
            {
                Collider c = sharedSplashBuffer[i];
                if (c == null) continue;

                IDamageable target = c.GetComponentInParent<IDamageable>();
                if (target == null || target.IsDead || target.Team == attackerTeam) continue;
                if (targetFilter == UnitTargetType.BuildingsOnly && !target.IsBuilding) continue;
                if (targetFilter == UnitTargetType.GroundOnly && target.IsFlying) continue;

                if (hitTargets.Add(target))
                {
                    target.TakeDamage(damage, attackerTeam);
                }
            }
        }
    }
}
