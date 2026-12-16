using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Collection;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Mathematics;
using Game.Core.Towers;

namespace Game.Core.Abilities
{
    /// <summary>One ability of the deck in this battle (slot 0 = key 1, slot 1 = key 2).</summary>
    public sealed class AbilitySlot
    {
        internal AbilitySlot(CardDefinition card, float power)
        {
            Card = card;
            Power = power;
            CooldownLeft = card.Ability.InitialCooldown;
        }

        public CardDefinition Card { get; }

        public AbilityDefinition Definition => Card.Ability;

        /// <summary>Card-level multiplier of damage, boost value and repaired HP.</summary>
        public float Power { get; }

        public float CooldownLeft { get; internal set; }

        public bool IsReady => CooldownLeft <= 0f;

        /// <summary>1 right after use, 0 when ready.</summary>
        public float CooldownFraction => Definition.Cooldown > 0f ? Math.Max(0f, CooldownLeft) / Definition.Cooldown : 0f;
    }

    public struct AbilityUsed : IGameEvent
    {
        public int Slot;
        public CardDefinition Card;

        /// <summary>The chosen point (AreaDamage only).</summary>
        public Vec2 Target;

        /// <summary>Where the ability hit: enemies hit, or boosted towers.</summary>
        public IReadOnlyList<Vec2> Positions;

        /// <summary>RepairBase: HP restored.</summary>
        public int Healed;
    }

    /// <summary>
    /// Active abilities (keys 1-2). Each has a cooldown in battle time; using one starts it again.
    /// Damage and effects go through <see cref="EnemyService"/> like tower hits (no source tower).
    /// </summary>
    public sealed class AbilityService
    {
        private readonly EnemyService _enemies;
        private readonly UpgradeService _upgrades;
        private readonly BuildService _build;
        private readonly BaseHealth _base;
        private readonly IEventBus _bus;
        private readonly List<AbilitySlot> _slots = new List<AbilitySlot>();
        private readonly List<Enemy> _hits = new List<Enemy>();

        public AbilityService(
            IReadOnlyList<CardDefinition> deck,
            CardLevels levels,
            EnemyService enemies,
            UpgradeService upgrades,
            BuildService build,
            BaseHealth baseHealth,
            IEventBus bus)
        {
            _enemies = enemies ?? throw new ArgumentNullException(nameof(enemies));
            _upgrades = upgrades ?? throw new ArgumentNullException(nameof(upgrades));
            _build = build ?? throw new ArgumentNullException(nameof(build));
            _base = baseHealth ?? throw new ArgumentNullException(nameof(baseHealth));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            foreach (var card in deck)
            {
                if (card.Type == CardType.Ability && card.Ability != null)
                {
                    _slots.Add(new AbilitySlot(card, levels.PowerOf(card.Id)));
                }
            }
        }

        public IReadOnlyList<AbilitySlot> Slots => _slots;

        public void Tick(float deltaTime)
        {
            foreach (var slot in _slots)
            {
                if (slot.CooldownLeft > 0f)
                {
                    slot.CooldownLeft = Math.Max(0f, slot.CooldownLeft - deltaTime);
                }
            }
        }

        public bool CanUse(int slot)
        {
            return slot >= 0 && slot < _slots.Count && _slots[slot].IsReady;
        }

        /// <summary>Uses the ability; <paramref name="target"/> matters only for AreaDamage. False if not ready.</summary>
        public bool Use(int slot, Vec2 target)
        {
            if (!CanUse(slot))
            {
                return false;
            }

            var ability = _slots[slot];
            var definition = ability.Definition;
            var positions = new List<Vec2>();
            var healed = 0;
            switch (definition.Kind)
            {
                case AbilityKind.AreaDamage:
                    HitEnemies(definition, ability.Power, positions, enemy => TargetSelector.IsInRange(target, definition.Radius, enemy));
                    break;
                case AbilityKind.Nova:
                    HitEnemies(definition, ability.Power, positions, _ => true);
                    break;
                case AbilityKind.TowerBoost:
                    _upgrades.AddTemporary(definition.Stat, definition.Value * ability.Power, definition.Duration);
                    foreach (var tower in _build.Towers)
                    {
                        positions.Add(tower.Position);
                    }

                    break;
                case AbilityKind.RepairBase:
                    healed = _base.Heal((int)Math.Round(definition.Heal * ability.Power));
                    break;
            }

            ability.CooldownLeft = definition.Cooldown;
            _bus.Publish(new AbilityUsed
            {
                Slot = slot,
                Card = ability.Card,
                Target = target,
                Positions = positions,
                Healed = healed,
            });
            return true;
        }

        private void HitEnemies(AbilityDefinition definition, float power, List<Vec2> positions, Func<Enemy, bool> isHit)
        {
            // Collect first: damage can kill, and killed enemies must not be hit twice.
            _hits.Clear();
            foreach (var enemy in _enemies.Active)
            {
                if (enemy.IsAlive && TargetSelector.CanTarget(definition.Targets, enemy) && isHit(enemy))
                {
                    _hits.Add(enemy);
                }
            }

            foreach (var enemy in _hits)
            {
                positions.Add(enemy.Position);
                foreach (var effect in definition.Effects)
                {
                    enemy.Statuses.Apply(effect);
                }

                _enemies.ApplyDamage(enemy, definition.Damage * power, definition.DamageType, false, EnemyService.NoSourceTower);
            }
        }
    }
}
