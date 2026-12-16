using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Mathematics;

namespace Game.Core.Combat
{
    /// <summary>Picks the enemy a tower shoots at. Ties are broken by the lower enemy id (spawned earlier).</summary>
    public static class TargetSelector
    {
        public static bool CanTarget(TargetLayer layer, Enemy enemy)
        {
            switch (layer)
            {
                case TargetLayer.Ground: return !enemy.IsFlying;
                case TargetLayer.Air: return enemy.IsFlying;
                default: return true;
            }
        }

        public static bool IsInRange(Vec2 origin, float range, Enemy enemy)
        {
            var offset = enemy.Position - origin;
            return offset.X * offset.X + offset.Y * offset.Y <= range * range;
        }

        /// <summary>Best living, reachable enemy within range for the priority, or null.</summary>
        public static Enemy Select(Vec2 origin, float range, TargetLayer layer, TargetPriority priority, IReadOnlyList<Enemy> enemies)
        {
            Enemy best = null;
            for (var i = 0; i < enemies.Count; i++)
            {
                var candidate = enemies[i];
                if (!candidate.IsAlive || !CanTarget(layer, candidate) || !IsInRange(origin, range, candidate))
                {
                    continue;
                }

                if (best == null || IsBetter(candidate, best, origin, priority))
                {
                    best = candidate;
                }
            }

            return best;
        }

        private static bool IsBetter(Enemy candidate, Enemy best, Vec2 origin, TargetPriority priority)
        {
            float candidateScore;
            float bestScore;
            switch (priority)
            {
                case TargetPriority.Last:
                    candidateScore = -candidate.RemainingDistance;
                    bestScore = -best.RemainingDistance;
                    break;
                case TargetPriority.Strongest:
                    candidateScore = -candidate.Hp;
                    bestScore = -best.Hp;
                    break;
                case TargetPriority.Closest:
                    candidateScore = Vec2.Distance(origin, candidate.Position);
                    bestScore = Vec2.Distance(origin, best.Position);
                    break;
                default:
                    candidateScore = candidate.RemainingDistance;
                    bestScore = best.RemainingDistance;
                    break;
            }

            // Lower score wins; equal scores fall back to the older enemy so the choice is stable.
            if (candidateScore != bestScore)
            {
                return candidateScore < bestScore;
            }

            return candidate.Id < best.Id;
        }
    }
}
