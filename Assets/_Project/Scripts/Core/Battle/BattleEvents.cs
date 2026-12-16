using Game.Core.Events;

namespace Game.Core.Battle
{
    public struct BaseHealthChanged : IGameEvent
    {
        public int Current;
        public int Max;

        /// <summary>Negative when damaged, 0 for the initial state broadcast.</summary>
        public int Delta;
    }

    /// <summary>Published once, when the base reaches 0 HP: the battle is lost.</summary>
    public struct BaseDestroyed : IGameEvent
    {
    }

    public struct EnemySpawned : IGameEvent
    {
        public int EnemyId;
    }

    public struct EnemyReachedBase : IGameEvent
    {
        public int EnemyId;
        public int Damage;
    }

    public enum EnemyRemovalReason
    {
        ReachedBase = 0,
        Killed = 1,
        Cleared = 2,
    }

    /// <summary>The enemy is gone from the simulation; views must release it.</summary>
    public struct EnemyRemoved : IGameEvent
    {
        public int EnemyId;
        public EnemyRemovalReason Reason;
    }

    /// <summary>Routes were (re)computed, e.g. after the road network changed.</summary>
    public struct RoutesChanged : IGameEvent
    {
    }
}
