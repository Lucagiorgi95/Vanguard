using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Mathematics;

namespace Game.Core.Battle
{
    /// <summary>Per-spawn multipliers (wave scaling).</summary>
    public readonly struct EnemyModifiers
    {
        public static EnemyModifiers None => new EnemyModifiers(1f, 1f);

        public readonly float HpMultiplier;
        public readonly float SpeedMultiplier;

        public EnemyModifiers(float hpMultiplier, float speedMultiplier)
        {
            HpMultiplier = hpMultiplier;
            SpeedMultiplier = speedMultiplier;
        }
    }

    /// <summary>Runtime state of one enemy. Views read it every frame; only EnemyService writes it.</summary>
    public sealed class Enemy
    {
        internal Enemy(int id, EnemyDefinition definition, string spawnId, Route route, int routeVariant, EnemyModifiers modifiers, float startDistance = 0f)
        {
            Modifiers = modifiers;
            Distance = startDistance;
            SummonTimer = definition.Summon != null ? definition.Summon.Interval : 0f;
            HealTimer = definition.Heal != null ? definition.Heal.Interval : 0f;
            Id = id;
            RouteVariant = routeVariant;
            Definition = definition;
            SpawnId = spawnId;
            Route = route;
            MaxHp = definition.MaxHp * modifiers.HpMultiplier;
            Hp = MaxHp;
            BaseSpeed = definition.Speed * modifiers.SpeedMultiplier;
            IsAlive = true;
            route.Sample(startDistance, out var position, out var direction);
            Position = position;
            Direction = direction;
        }

        public int Id { get; }

        /// <summary>Wave scaling it was spawned with (inherited by the enemies it summons or splits into).</summary>
        public EnemyModifiers Modifiers { get; }

        public bool IsBoss => Definition.Boss;

        internal float SummonTimer { get; set; }

        internal float HealTimer { get; set; }

        public EnemyDefinition Definition { get; }

        public string SpawnId { get; }

        public Route Route { get; private set; }

        /// <summary>Which junction branches this enemy takes (see <see cref="RouteService"/>).</summary>
        public int RouteVariant { get; }

        public float MaxHp { get; }

        public float Hp { get; internal set; }

        /// <summary>Speed after wave scaling, before status effects (cells/s).</summary>
        public float BaseSpeed { get; }

        public float CurrentSpeed => BaseSpeed * Statuses.SpeedMultiplier;

        /// <summary>False from the moment it dies or reaches the base; it leaves the lists at the end of the tick.</summary>
        public bool IsAlive { get; internal set; }

        public bool IsFlying => Definition.Movement == MovementType.Air;

        public StatusEffects Statuses { get; } = new StatusEffects();

        /// <summary>Cells travelled along the route.</summary>
        public float Distance { get; private set; }

        /// <summary>Cells left before the base: used by the "first"/"last" target priorities.</summary>
        public float RemainingDistance => Route.TotalLength - Distance;

        public Vec2 Position { get; private set; }

        /// <summary>Unit heading, for facing the model.</summary>
        public Vec2 Direction { get; private set; }

        public float HpFraction => MaxHp > 0f ? Hp / MaxHp : 0f;

        /// <summary>Applies a status effect, weakened by the enemy's control resistance.</summary>
        public void ApplyEffect(StatusEffectDefinition effect)
        {
            Statuses.Apply(effect, Definition.ControlResist);
        }

        /// <summary>Switches to a new route that starts where the enemy stands now.</summary>
        internal void Reroute(Route route)
        {
            Route = route;
            Distance = 0f;
            route.Sample(0f, out var position, out var direction);
            Position = position;
            if (direction.Length > 0f)
            {
                Direction = direction;
            }
        }

        /// <summary>Moves along the route. Returns true once the end (the base) is reached.</summary>
        internal bool Advance(float deltaTime)
        {
            Distance += CurrentSpeed * deltaTime;
            Route.Sample(Distance, out var position, out var direction);
            Position = position;
            Direction = direction;
            return Distance >= Route.TotalLength;
        }
    }

    /// <summary>
    /// Owns every enemy: spawning, movement, damage, status effects, death and leaks.
    /// Dead or leaked enemies are flagged immediately (IsAlive = false) and leave the lists
    /// in <see cref="RemoveDead"/>, so nothing is removed while other systems iterate.
    /// </summary>
    public sealed class EnemyService
    {
        /// <summary>Source tower id for damage that no tower dealt directly (poison, burn).</summary>
        public const int NoSourceTower = -1;

        /// <summary>Cells between two enemies summoned or split at the same moment.</summary>
        private const float ChildSpacing = 0.3f;

        private readonly IEventBus _bus;
        private readonly RouteService _routes;
        private readonly BaseHealth _base;
        private readonly CombatConfig _combat;
        private readonly List<Enemy> _active = new List<Enemy>();
        private readonly Dictionary<int, Enemy> _byId = new Dictionary<int, Enemy>();
        private readonly List<(Enemy Enemy, EnemyRemovalReason Reason)> _pendingRemoval = new List<(Enemy, EnemyRemovalReason)>();
        private readonly List<(EnemyDefinition Definition, Enemy Parent, float Distance)> _pendingSpawns =
            new List<(EnemyDefinition, Enemy, float)>();
        private readonly IReadOnlyDictionary<string, EnemyDefinition> _definitions;
        private int _nextId = 1;

        /// <param name="definitions">Enemy types by id, for summons and splits (null: those abilities do nothing).</param>
        public EnemyService(
            IEventBus bus,
            RouteService routes,
            BaseHealth baseHealth,
            CombatConfig combat,
            IReadOnlyDictionary<string, EnemyDefinition> definitions = null)
        {
            _definitions = definitions;
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _routes = routes ?? throw new ArgumentNullException(nameof(routes));
            _base = baseHealth ?? throw new ArgumentNullException(nameof(baseHealth));
            _combat = combat ?? throw new ArgumentNullException(nameof(combat));
        }

        /// <summary>Every enemy still in the lists (check <see cref="Enemy.IsAlive"/> during a tick).</summary>
        public IReadOnlyList<Enemy> Active => _active;

        public int AliveCount
        {
            get
            {
                var count = 0;
                foreach (var enemy in _active)
                {
                    if (enemy.IsAlive)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool TryGet(int id, out Enemy enemy)
        {
            return _byId.TryGetValue(id, out enemy);
        }

        public Enemy Spawn(EnemyDefinition definition, string spawnId)
        {
            return Spawn(definition, spawnId, EnemyModifiers.None);
        }

        public Enemy Spawn(EnemyDefinition definition, string spawnId, EnemyModifiers modifiers)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            Route route;
            var variant = 0;
            if (definition.Movement == MovementType.Air)
            {
                _routes.TryGetAirRoute(spawnId, out route);
            }
            else
            {
                variant = _routes.NextVariant(spawnId);
                _routes.TryGetRoute(spawnId, variant, out route);
            }

            if (route == null)
            {
                throw new InvalidOperationException($"No route for spawn '{spawnId}'.");
            }

            var enemy = new Enemy(_nextId++, definition, spawnId, route, variant, modifiers);
            _active.Add(enemy);
            _byId.Add(enemy.Id, enemy);
            _bus.Publish(new EnemySpawned { EnemyId = enemy.Id, IsBoss = definition.Boss });
            return enemy;
        }

        /// <summary>Damage over time, then movement; enemies reaching the base damage it.</summary>
        public void Tick(float deltaTime)
        {
            foreach (var enemy in _active)
            {
                if (!enemy.IsAlive)
                {
                    continue;
                }

                enemy.Statuses.Tick(deltaTime, out var poisonDamage, out var burnDamage);
                ApplyDamage(enemy, poisonDamage, DamageType.Poison, false, NoSourceTower);
                ApplyDamage(enemy, burnDamage, DamageType.Fire, false, NoSourceTower);
                if (!enemy.IsAlive)
                {
                    continue;
                }

                TickAbilities(enemy, deltaTime);
                if (!enemy.Advance(deltaTime))
                {
                    continue;
                }

                var damage = enemy.Definition.BaseDamage;
                enemy.IsAlive = false;
                _bus.Publish(new EnemyReachedBase { EnemyId = enemy.Id, Damage = damage, IsBoss = enemy.IsBoss });
                _pendingRemoval.Add((enemy, EnemyRemovalReason.ReachedBase));
                _base.ApplyDamage(damage);
            }

            FlushSpawns();
        }

        /// <summary>
        /// Applies mitigated damage. Returns the HP actually removed.
        /// Killing blows publish <see cref="EnemyKilled"/> right away.
        /// </summary>
        public float ApplyDamage(Enemy enemy, float rawDamage, DamageType type, bool isCritical, int sourceTowerId)
        {
            if (enemy == null || !enemy.IsAlive || rawDamage <= 0f)
            {
                return 0f;
            }

            var definition = enemy.Definition;
            var mitigated = DamageCalculator.Mitigate(
                rawDamage, type, definition.Armor, enemy.Statuses.ArmorBreak, definition.MagicResist, _combat.MaxDamageReduction);
            var dealt = Math.Min(mitigated, enemy.Hp);
            enemy.Hp -= dealt;
            _bus.Publish(new EnemyDamaged
            {
                EnemyId = enemy.Id,
                Amount = mitigated,
                Type = type,
                IsCritical = isCritical,
                IsDamageOverTime = sourceTowerId == NoSourceTower,
                Position = enemy.Position,
            });

            if (enemy.Hp <= 0f)
            {
                enemy.Hp = 0f;
                enemy.IsAlive = false;
                _bus.Publish(new EnemyKilled
                {
                    EnemyId = enemy.Id,
                    EnemyDefinitionId = definition.Id,
                    Exp = definition.Exp,
                    Position = enemy.Position,
                    SourceTowerId = sourceTowerId,
                    IsBoss = definition.Boss,
                });
                _pendingRemoval.Add((enemy, EnemyRemovalReason.Killed));
                if (definition.Split != null)
                {
                    QueueSpawns(definition.Split.Enemy, definition.Split.Count, enemy);
                }
            }

            return dealt;
        }

        /// <summary>
        /// Gives every live ground enemy a new route from where it stands (call after the roads changed and
        /// <see cref="RouteService.Recalculate"/> succeeded). Flying enemies ignore roads.
        /// </summary>
        public void RerouteGround()
        {
            foreach (var enemy in _active)
            {
                if (!enemy.IsAlive || enemy.IsFlying)
                {
                    continue;
                }

                var route = _routes.RerouteFrom(enemy.Route, enemy.Distance, enemy.Position, enemy.RouteVariant);
                if (route != null)
                {
                    enemy.Reroute(route);
                }
            }
        }

        /// <summary>Summon and heal timers of one live enemy.</summary>
        private void TickAbilities(Enemy enemy, float deltaTime)
        {
            var definition = enemy.Definition;
            if (definition.Summon != null)
            {
                enemy.SummonTimer -= deltaTime;
                if (enemy.SummonTimer <= 0f)
                {
                    enemy.SummonTimer += definition.Summon.Interval;
                    QueueSpawns(definition.Summon.Enemy, definition.Summon.Count, enemy);
                }
            }

            if (definition.Heal != null)
            {
                enemy.HealTimer -= deltaTime;
                if (enemy.HealTimer <= 0f)
                {
                    enemy.HealTimer += definition.Heal.Interval;
                    HealAround(enemy, definition.Heal);
                }
            }
        }

        private void HealAround(Enemy healer, EnemyHealDefinition heal)
        {
            var amount = heal.Amount * healer.Modifiers.HpMultiplier;
            foreach (var other in _active)
            {
                if (!other.IsAlive || other.Hp >= other.MaxHp || !TargetSelector.IsInRange(healer.Position, heal.Radius, other))
                {
                    continue;
                }

                var restored = Math.Min(amount, other.MaxHp - other.Hp);
                other.Hp += restored;
                _bus.Publish(new EnemyHealed { EnemyId = other.Id, Amount = restored, Position = other.Position });
            }
        }

        /// <summary>Children appear on the parent's route, a little behind one another (never before the route start).</summary>
        private void QueueSpawns(string enemyId, int count, Enemy parent)
        {
            if (_definitions == null || !_definitions.TryGetValue(enemyId, out var definition))
            {
                return;
            }

            for (var i = 0; i < count; i++)
            {
                _pendingSpawns.Add((definition, parent, Math.Max(0f, parent.Distance - i * ChildSpacing)));
            }
        }

        /// <summary>Adds queued children to the lists; called outside any iteration of the active list.</summary>
        private void FlushSpawns()
        {
            foreach (var (definition, parent, distance) in _pendingSpawns)
            {
                var enemy = new Enemy(_nextId++, definition, parent.SpawnId, parent.Route, parent.RouteVariant, parent.Modifiers, distance);
                _active.Add(enemy);
                _byId.Add(enemy.Id, enemy);
                _bus.Publish(new EnemySpawned { EnemyId = enemy.Id, IsBoss = definition.Boss, IsSummoned = true });
            }

            _pendingSpawns.Clear();
        }

        /// <summary>Drops dead and leaked enemies from the lists and tells the views (EnemyRemoved).</summary>
        public void RemoveDead()
        {
            FlushSpawns();
            if (_pendingRemoval.Count == 0)
            {
                return;
            }

            foreach (var (enemy, reason) in _pendingRemoval)
            {
                _active.Remove(enemy);
                _byId.Remove(enemy.Id);
                _bus.Publish(new EnemyRemoved { EnemyId = enemy.Id, Reason = reason });
            }

            _pendingRemoval.Clear();
        }

        /// <summary>Removes every enemy (end of battle, restart).</summary>
        public void Clear()
        {
            _pendingSpawns.Clear();
            foreach (var enemy in _active)
            {
                if (enemy.IsAlive)
                {
                    enemy.IsAlive = false;
                    _pendingRemoval.Add((enemy, EnemyRemovalReason.Cleared));
                }
            }

            RemoveDead();
        }
    }
}
