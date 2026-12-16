using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Mathematics;
using Game.Core.Randomness;
using Game.Core.Towers;

namespace Game.Core.Combat
{
    /// <summary>A shot in flight. It homes on its target; if the target dies first it lands where the target was.</summary>
    public sealed class Projectile
    {
        internal Projectile(int id, Tower tower, TowerStats stats, Enemy target, bool isCritical)
        {
            Id = id;
            TowerId = tower.Id;
            Stats = stats;
            Layer = tower.Definition.Targets;
            Position = tower.Position;
            TargetId = target.Id;
            AimPoint = target.Position;
            Origin = tower.Position;
            TargetFlying = target.IsFlying;
            IsCritical = isCritical;
        }

        public int Id { get; }

        public int TowerId { get; }

        /// <summary>Stats copied at launch: upgrading the tower mid-flight does not change this shot.</summary>
        public TowerStats Stats { get; }

        public TargetLayer Layer { get; }

        /// <summary>Where the shot left the tower.</summary>
        public Vec2 Origin { get; }

        public Vec2 Position { get; internal set; }

        public int TargetId { get; }

        /// <summary>Last known target position.</summary>
        public Vec2 AimPoint { get; internal set; }

        public bool IsCritical { get; }

        /// <summary>The target flies: views raise the shot towards it.</summary>
        public bool TargetFlying { get; }

        public float Damage => IsCritical ? Stats.Damage * Stats.Level.CritMultiplier : Stats.Damage;
    }

    public struct ProjectileFired : IGameEvent
    {
        public Projectile Projectile;
    }

    public struct ProjectileImpact : IGameEvent
    {
        public int ProjectileId;
        public Vec2 Position;

        /// <summary>0 for single-target shots.</summary>
        public float SplashRadius;

        /// <summary>The shot was aimed at a flying enemy (the impact happens in the air).</summary>
        public bool InAir;
    }

    public struct ProjectileRemoved : IGameEvent
    {
        public int ProjectileId;
    }

    /// <summary>
    /// Towers acquire targets and fire; projectiles fly and resolve damage, splash and status effects.
    /// A tower that finds no target stays ready (cooldown held at 0) and fires as soon as one enters range.
    /// </summary>
    public sealed class CombatService
    {
        private readonly IEventBus _bus;
        private readonly EnemyService _enemies;
        private readonly BuildService _build;
        private readonly CombatConfig _config;
        private readonly IGameRandom _random;
        private readonly List<Projectile> _projectiles = new List<Projectile>();
        private readonly List<Enemy> _hitBuffer = new List<Enemy>();
        private int _nextProjectileId = 1;

        public CombatService(IEventBus bus, EnemyService enemies, BuildService build, CombatConfig config, IGameRandom random)
        {
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _enemies = enemies ?? throw new ArgumentNullException(nameof(enemies));
            _build = build ?? throw new ArgumentNullException(nameof(build));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        public IReadOnlyList<Projectile> Projectiles => _projectiles;

        public void Tick(float deltaTime)
        {
            UpdateTowers(deltaTime);
            UpdateProjectiles(deltaTime);
        }

        /// <summary>Removes every projectile in flight (end of battle).</summary>
        public void Clear()
        {
            foreach (var projectile in _projectiles)
            {
                _bus.Publish(new ProjectileRemoved { ProjectileId = projectile.Id });
            }

            _projectiles.Clear();
        }

        private void UpdateTowers(float deltaTime)
        {
            var towers = _build.Towers;
            for (var i = 0; i < towers.Count; i++)
            {
                var tower = towers[i];
                tower.Cooldown -= deltaTime;
                if (tower.Cooldown > 0f)
                {
                    continue;
                }

                var stats = tower.Stats;
                var target = TargetSelector.Select(tower.Position, stats.Range, tower.Definition.Targets, tower.Priority, _enemies.Active);
                if (target == null)
                {
                    tower.Cooldown = 0f; // Stay ready instead of banking shots while idle.
                    tower.CurrentTargetId = -1;
                    continue;
                }

                tower.CurrentTargetId = target.Id;
                var isCritical = stats.CritChance > 0f && _random.NextFloat() < stats.CritChance;
                var projectile = new Projectile(_nextProjectileId++, tower, stats, target, isCritical);
                _projectiles.Add(projectile);
                _bus.Publish(new ProjectileFired { Projectile = projectile });

                // += keeps the average rate exact even when a frame overshoots the cooldown.
                tower.Cooldown += stats.FireInterval;
            }
        }

        private void UpdateProjectiles(float deltaTime)
        {
            for (var i = _projectiles.Count - 1; i >= 0; i--)
            {
                var projectile = _projectiles[i];
                if (_enemies.TryGet(projectile.TargetId, out var target) && target.IsAlive)
                {
                    projectile.AimPoint = target.Position;
                }

                var toAim = projectile.AimPoint - projectile.Position;
                var distance = toAim.Length;
                var step = projectile.Stats.Level.ProjectileSpeed * deltaTime;
                if (distance > step && distance > _config.ProjectileHitRadius)
                {
                    projectile.Position += toAim * (step / distance);
                    continue;
                }

                projectile.Position = projectile.AimPoint;
                Resolve(projectile);
                _projectiles.RemoveAt(i);
                _bus.Publish(new ProjectileRemoved { ProjectileId = projectile.Id });
            }
        }

        private void Resolve(Projectile projectile)
        {
            var stats = projectile.Stats;
            _bus.Publish(new ProjectileImpact
            {
                ProjectileId = projectile.Id,
                Position = projectile.AimPoint,
                SplashRadius = stats.SplashRadius,
                InAir = projectile.TargetFlying,
            });

            _hitBuffer.Clear();
            if (stats.SplashRadius > 0f)
            {
                // Collect first: damage may kill enemies, and dead enemies must not be hit twice.
                foreach (var enemy in _enemies.Active)
                {
                    if (enemy.IsAlive
                        && TargetSelector.CanTarget(projectile.Layer, enemy)
                        && TargetSelector.IsInRange(projectile.AimPoint, stats.SplashRadius, enemy))
                    {
                        _hitBuffer.Add(enemy);
                    }
                }
            }
            else if (_enemies.TryGet(projectile.TargetId, out var target) && target.IsAlive)
            {
                _hitBuffer.Add(target);
            }

            foreach (var enemy in _hitBuffer)
            {
                // Effects first, so an armour break also boosts the hit that applies it.
                foreach (var effect in stats.Level.Effects)
                {
                    enemy.Statuses.Apply(effect);
                }

                _enemies.ApplyDamage(enemy, projectile.Damage, stats.Level.DamageType, projectile.IsCritical, projectile.TowerId);
            }
        }
    }
}
