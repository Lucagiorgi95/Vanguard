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

    /// <summary>A temporary tower bonus (ability) started or ended: tower stats changed.</summary>
    public struct TowerBoostChanged : IGameEvent
    {
        public bool Active;
    }

    /// <summary>
    /// Tower bonuses for one battle. Upgrade cards add permanent bonuses (their value scaled by the card level);
    /// abilities add temporary ones. Bonuses of the same stat add up: stat × (1 + b1 + b2 …); crit chance adds
    /// absolute values. Each tower type also has a base power from its card level (damage × power).
    /// </summary>
    public sealed class UpgradeService
    {
        private const float MaxCritChance = 1f;

        private readonly IEventBus _bus;
        private readonly List<Bonus> _active = new List<Bonus>();
        private readonly List<Bonus> _temporary = new List<Bonus>();
        private readonly Dictionary<string, int> _stacks = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _towerPower = new Dictionary<string, float>();

        public UpgradeService(IEventBus bus)
        {
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        }

        public int ActiveCount => _active.Count;

        public bool HasTemporaryBoost => _temporary.Count > 0;

        public int StacksOf(string cardId)
        {
            return _stacks.TryGetValue(cardId, out var stacks) ? stacks : 0;
        }

        /// <summary>False once the card reached its maxStacks.</summary>
        public bool CanTake(CardDefinition card)
        {
            return card.MaxStacks <= 0 || StacksOf(card.Id) < card.MaxStacks;
        }

        /// <summary>Damage multiplier of a tower type (from its card level). Default 1.</summary>
        public void SetTowerPower(string towerId, float power)
        {
            _towerPower[towerId] = power;
        }

        public float TowerPower(string towerId)
        {
            return _towerPower.TryGetValue(towerId, out var power) ? power : 1f;
        }

        /// <param name="power">Card-level multiplier of the bonus value.</param>
        public void Apply(CardDefinition card, float power = 1f)
        {
            if (card?.Upgrade == null)
            {
                throw new ArgumentException("Not an upgrade card.", nameof(card));
            }

            _active.Add(new Bonus(card.Upgrade.Scope, card.Upgrade.Tag, card.Upgrade.Tower, card.Upgrade.Stat, card.Upgrade.Value * power, 0f));
            var stacks = StacksOf(card.Id) + 1;
            _stacks[card.Id] = stacks;
            _bus.Publish(new UpgradeApplied { Card = card, Stacks = stacks });
        }

        /// <summary>A bonus to every tower for <paramref name="duration"/> seconds of battle time.</summary>
        public void AddTemporary(UpgradeStat stat, float value, float duration)
        {
            _temporary.Add(new Bonus(UpgradeScope.All, default, null, stat, value, duration));
            _bus.Publish(new TowerBoostChanged { Active = true });
        }

        /// <summary>Counts down temporary bonuses.</summary>
        public void Tick(float deltaTime)
        {
            var expired = false;
            for (var i = _temporary.Count - 1; i >= 0; i--)
            {
                var bonus = _temporary[i];
                bonus.Remaining -= deltaTime;
                if (bonus.Remaining <= 0f)
                {
                    _temporary.RemoveAt(i);
                    expired = true;
                }
                else
                {
                    _temporary[i] = bonus;
                }
            }

            if (expired)
            {
                _bus.Publish(new TowerBoostChanged { Active = _temporary.Count > 0 });
            }
        }

        public TowerStats GetStats(TowerDefinition tower, int level)
        {
            var data = tower.Levels[level - 1];
            float damage = 0f, range = 0f, fireRate = 0f, splash = 0f, crit = 0f;
            Sum(_active, tower, ref damage, ref range, ref fireRate, ref splash, ref crit);
            Sum(_temporary, tower, ref damage, ref range, ref fireRate, ref splash, ref crit);

            return new TowerStats(
                data,
                data.Damage * TowerPower(tower.Id) * (1f + damage),
                data.Range * (1f + range),
                data.FireInterval / (1f + fireRate),
                data.SplashRadius * (1f + splash),
                Math.Min(MaxCritChance, data.CritChance + crit));
        }

        public static bool Applies(UpgradeDefinition upgrade, TowerDefinition tower)
        {
            return Applies(upgrade.Scope, upgrade.Tag, upgrade.Tower, tower);
        }

        private static bool Applies(UpgradeScope scope, DamageType tag, string towerId, TowerDefinition tower)
        {
            switch (scope)
            {
                case UpgradeScope.Tag: return tower.Tags.Contains(tag);
                case UpgradeScope.Tower: return towerId == tower.Id;
                default: return true;
            }
        }

        private static void Sum(List<Bonus> bonuses, TowerDefinition tower,
            ref float damage, ref float range, ref float fireRate, ref float splash, ref float crit)
        {
            foreach (var bonus in bonuses)
            {
                if (!Applies(bonus.Scope, bonus.Tag, bonus.Tower, tower))
                {
                    continue;
                }

                switch (bonus.Stat)
                {
                    case UpgradeStat.Damage: damage += bonus.Value; break;
                    case UpgradeStat.Range: range += bonus.Value; break;
                    case UpgradeStat.FireRate: fireRate += bonus.Value; break;
                    case UpgradeStat.SplashRadius: splash += bonus.Value; break;
                    case UpgradeStat.CritChance: crit += bonus.Value; break;
                }
            }
        }

        private struct Bonus
        {
            public readonly UpgradeScope Scope;
            public readonly DamageType Tag;
            public readonly string Tower;
            public readonly UpgradeStat Stat;
            public readonly float Value;
            public float Remaining;

            public Bonus(UpgradeScope scope, DamageType tag, string tower, UpgradeStat stat, float value, float remaining)
            {
                Scope = scope;
                Tag = tag;
                Tower = tower;
                Stat = stat;
                Value = value;
                Remaining = remaining;
            }
        }
    }
}
