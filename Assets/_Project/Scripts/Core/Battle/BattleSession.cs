using System;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;

namespace Game.Core.Battle
{
    /// <summary>
    /// One battle on one map: owns the grid, routes, base and enemies, and advances them each tick.
    /// The presentation layer calls <see cref="Tick"/> with the frame time and draws the state.
    /// </summary>
    public sealed class BattleSession
    {
        private readonly GameData _data;

        public BattleSession(GameData data, MapDefinition map, IEventBus bus)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Events = bus ?? throw new ArgumentNullException(nameof(bus));

            Grid = MapBuilder.Build(map);
            Routes = new RouteService(Grid, map.Spawns, map.Base, bus);
            if (!Routes.Recalculate())
            {
                throw new InvalidOperationException($"Map '{map.Id}': some spawn cannot reach the base.");
            }

            Base = new BaseHealth(data.Config.Base.MaxHp, bus);
            Enemies = new EnemyService(bus, Routes, Base);
        }

        public MapDefinition Map { get; }

        public IEventBus Events { get; }

        public GridMap Grid { get; }

        public RouteService Routes { get; }

        public BaseHealth Base { get; }

        public EnemyService Enemies { get; }

        public bool IsOver => Base.IsDestroyed;

        /// <summary>Broadcasts the initial state. Call once, after the views have subscribed.</summary>
        public void Start()
        {
            Base.PublishState();
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Time cannot flow backwards.");
            }

            if (IsOver)
            {
                return;
            }

            Enemies.Tick(deltaTime);
        }

        public Enemy SpawnEnemy(string enemyId, string spawnId)
        {
            if (!_data.Enemies.TryGetValue(enemyId, out var definition))
            {
                throw new ArgumentException($"Unknown enemy '{enemyId}'.", nameof(enemyId));
            }

            return Enemies.Spawn(definition, spawnId);
        }
    }
}
