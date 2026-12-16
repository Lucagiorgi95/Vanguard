using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Mathematics;

namespace Game.Core.Battle
{
    /// <summary>Runtime state of one enemy. Views read it every frame; only EnemyService writes it.</summary>
    public sealed class Enemy
    {
        internal Enemy(int id, EnemyDefinition definition, string spawnId, Route route)
        {
            Id = id;
            Definition = definition;
            SpawnId = spawnId;
            Route = route;
            MaxHp = definition.MaxHp;
            Hp = definition.MaxHp;
            route.Sample(0f, out var position, out var direction);
            Position = position;
            Direction = direction;
        }

        public int Id { get; }

        public EnemyDefinition Definition { get; }

        public string SpawnId { get; }

        public Route Route { get; }

        public float MaxHp { get; }

        public float Hp { get; internal set; }

        /// <summary>Cells travelled along the route.</summary>
        public float Distance { get; private set; }

        /// <summary>Cells left before the base: the "first"/"last" targeting priorities use it (M2).</summary>
        public float RemainingDistance => Route.TotalLength - Distance;

        public Vec2 Position { get; private set; }

        /// <summary>Unit heading, for facing the model.</summary>
        public Vec2 Direction { get; private set; }

        /// <summary>Moves along the route. Returns true once the end (the base) is reached.</summary>
        internal bool Advance(float deltaTime)
        {
            Distance += Definition.Speed * deltaTime;
            Route.Sample(Distance, out var position, out var direction);
            Position = position;
            Direction = direction;
            return Distance >= Route.TotalLength;
        }
    }

    /// <summary>Spawns ground enemies, moves them along their route and damages the base on arrival.</summary>
    public sealed class EnemyService
    {
        private readonly IEventBus _bus;
        private readonly RouteService _routes;
        private readonly BaseHealth _base;
        private readonly List<Enemy> _active = new List<Enemy>();
        private readonly Dictionary<int, Enemy> _byId = new Dictionary<int, Enemy>();
        private int _nextId = 1;

        public EnemyService(IEventBus bus, RouteService routes, BaseHealth baseHealth)
        {
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _routes = routes ?? throw new ArgumentNullException(nameof(routes));
            _base = baseHealth ?? throw new ArgumentNullException(nameof(baseHealth));
        }

        public IReadOnlyList<Enemy> Active => _active;

        public bool TryGet(int id, out Enemy enemy)
        {
            return _byId.TryGetValue(id, out enemy);
        }

        public Enemy Spawn(EnemyDefinition definition, string spawnId)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (!_routes.TryGetRoute(spawnId, out var route))
            {
                throw new InvalidOperationException($"No route for spawn '{spawnId}'.");
            }

            var enemy = new Enemy(_nextId++, definition, spawnId, route);
            _active.Add(enemy);
            _byId.Add(enemy.Id, enemy);
            _bus.Publish(new EnemySpawned { EnemyId = enemy.Id });
            return enemy;
        }

        public void Tick(float deltaTime)
        {
            // Backwards so enemies can be removed while iterating.
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var enemy = _active[i];
                if (!enemy.Advance(deltaTime))
                {
                    continue;
                }

                var damage = enemy.Definition.BaseDamage;
                _bus.Publish(new EnemyReachedBase { EnemyId = enemy.Id, Damage = damage });
                RemoveAt(i, EnemyRemovalReason.ReachedBase);
                _base.ApplyDamage(damage);
            }
        }

        /// <summary>Removes every enemy (end of battle, restart).</summary>
        public void Clear()
        {
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                RemoveAt(i, EnemyRemovalReason.Cleared);
            }
        }

        private void RemoveAt(int index, EnemyRemovalReason reason)
        {
            var enemy = _active[index];
            _active.RemoveAt(index);
            _byId.Remove(enemy.Id);
            _bus.Publish(new EnemyRemoved { EnemyId = enemy.Id, Reason = reason });
        }
    }
}
