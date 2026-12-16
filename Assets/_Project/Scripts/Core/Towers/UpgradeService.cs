using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Events;

namespace Game.Core.Towers
{
    /// <summary>A tower's stats after every upgrade taken in this battle.</summary>
    public readonly struct TowerStats
    {
        public TowerStats(TowerLevelDefinition level, float damage, float range, float fireInterval, float splashRadius, float critChance)
        {
            Level = level;
            Damage = damage;
            Range = range;
            FireInterval = fireInterval;
            SplashRadius = splashRadius;
            CritChance = critChance;
        }

        /// <summary>The unmodified level data (model, projectile, damage type, effects, crit multiplier).</summary>
        public TowerLevelDefinition Level { get; }

        public float Damage { get; }

        public float Range { get; }

        public float FireInterval { get; }

        public float SplashRadius { get; }

        public float CritChance { get; }

        public float ShotsPerSecond => 1f / FireInterval;
    }

    public struct UpgradeApplied : IGameEvent
    {
        public CardDefinition Card;

        /// <summary>Times this card has been taken in the battle, this one included.</summary>
        public int Stacks;
    }

    /// <summary>
    /// Battle-long bonuses from Upgrade cards. Bonuses of the same stat add up:
    /// stat × (1 + b1 + b2 …); crit chance adds absolute values.
    /// </summary>
    public sealed class UpgradeService
    {
        private const float MaxCritChance = 1f;

        private readonly IEventBus _bus;
        private readonly List<UpgradeDefinition> _active = new List<UpgradeDefinition>();
        private readonly Dictionary<string, int> _stacks = new Dictionary<string, int>();

        public UpgradeService(IEventBus bus)
        {
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        }

        public IReadOnlyList<UpgradeDefinition> Active => _active;

        public int StacksOf(string cardId)
        {
            return _stacks.TryGetValue(cardId, out var stacks) ? stacks : 0;
        }

        /// <summary>False once the card reached its maxStacks.</summary>
        public bool CanTake(CardDefinition card)
        {
            return card.MaxStacks <= 0 || StacksOf(card.Id) < card.MaxStacks;
        }

        public void Apply(CardDefinition card)
        {
            if (card?.Upgrade == null)
            {
                throw new ArgumentException("Not an upgrade card.", nameof(card));
            }

            _active.Add(card.Upgrade);
            var stacks = StacksOf(card.Id) + 1;
            _stacks[card.Id] = stacks;
            _bus.Publish(new UpgradeApplied { Card = card, Stacks = stacks });
        }

        public TowerStats GetStats(TowerDefinition tower, int level)
        {
            var data = tower.Levels[level - 1];
            float damage = 0f, range = 0f, fireRate = 0f, splash = 0f, crit = 0f;
            foreach (var upgrade in _active)
            {
                if (!Applies(upgrade, tower))
                {
                    continue;
                }

                switch (upgrade.Stat)
                {
                    case UpgradeStat.Damage: damage += upgrade.Value; break;
                    case UpgradeStat.Range: range += upgrade.Value; break;
                    case UpgradeStat.FireRate: fireRate += upgrade.Value; break;
                    case UpgradeStat.SplashRadius: splash += upgrade.Value; break;
                    case UpgradeStat.CritChance: crit += upgrade.Value; break;
                }
            }

            return new TowerStats(
                data,
                data.Damage * (1f + damage),
                data.Range * (1f + range),
                data.FireInterval / (1f + fireRate),
                data.SplashRadius * (1f + splash),
                Math.Min(MaxCritChance, data.CritChance + crit));
        }

        public static bool Applies(UpgradeDefinition upgrade, TowerDefinition tower)
        {
            switch (upgrade.Scope)
            {
                case UpgradeScope.Tag: return tower.Tags.Contains(upgrade.Tag);
                case UpgradeScope.Tower: return upgrade.Tower == tower.Id;
                default: return true;
            }
        }
    }
}
