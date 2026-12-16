using Game.Core.Combat;
using Game.Core.Events;
using Game.Core.Mathematics;

namespace Game.Core.Battle
{
    /// <summary>The session is built and running; views cache the reference to read its state.</summary>
    public struct BattleStarted : IGameEvent
    {
        public BattleSession Session;
    }

    public enum BattleOutcome
    {
        None = 0,
        Victory = 1,
        Defeat = 2,
    }

    /// <summary>Published once when the battle is won or lost.</summary>
    public struct BattleEnded : IGameEvent
    {
        public BattleOutcome Outcome;
    }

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
        public bool IsBoss;

        /// <summary>True when it was summoned by another enemy or left behind by a split.</summary>
        public bool IsSummoned;
    }

    /// <summary>An enemy healer restored HP to a nearby enemy.</summary>
    public struct EnemyHealed : IGameEvent
    {
        public int EnemyId;
        public float Amount;
        public Vec2 Position;
    }

    public struct EnemyReachedBase : IGameEvent
    {
        public int EnemyId;
        public int Damage;
        public bool IsBoss;
    }

    /// <summary>Damage landed on an enemy (after armour). Drives damage numbers and hit flashes.</summary>
    public struct EnemyDamaged : IGameEvent
    {
        public int EnemyId;

        /// <summary>Mitigated damage of the hit (may exceed the HP that was left).</summary>
        public float Amount;

        public DamageType Type;
        public bool IsCritical;

        /// <summary>Poison/burn ticks arrive every frame: views aggregate them instead of showing each one.</summary>
        public bool IsDamageOverTime;

        public Vec2 Position;
    }

    /// <summary>An enemy died. Exp is collected by the experience system (M3).</summary>
    public struct EnemyKilled : IGameEvent
    {
        public int EnemyId;
        public string EnemyDefinitionId;
        public int Exp;
        public Vec2 Position;

        /// <summary>Tower that landed the killing blow, or -1 (damage over time).</summary>
        public int SourceTowerId;
        public bool IsBoss;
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
