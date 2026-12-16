using System;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Randomness;
using Game.Core.Towers;

namespace Game.Core.Battle
{
    /// <summary>
    /// One battle on one map: owns grid, routes, base, enemies, towers, projectiles and waves.
    /// The presentation layer calls <see cref="Tick"/> with the (scaled) frame time and draws the state.
    /// Tick order: waves spawn → enemies take damage over time and move → towers fire and projectiles land
    /// → dead enemies leave → victory check.
    /// </summary>
    public sealed class BattleSession
    {
        private readonly GameData _data;

        public BattleSession(GameData data, MapDefinition map, IEventBus bus, IGameRandom random)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            Map = map ?? throw new ArgumentNullException(nameof(map));
            Events = bus ?? throw new ArgumentNullException(nameof(bus));
            Random = random ?? throw new ArgumentNullException(nameof(random));

            if (!data.WaveSets.TryGetValue(map.WaveSet, out var waveSet))
            {
                throw new ArgumentException($"Map '{map.Id}' uses unknown wave set '{map.WaveSet}'.", nameof(map));
            }

            Grid = MapBuilder.Build(map);
            Routes = new RouteService(Grid, map.Spawns, map.Base, bus);
            if (!Routes.Recalculate())
            {
                throw new InvalidOperationException($"Map '{map.Id}': some spawn cannot reach the base.");
            }

            Base = new BaseHealth(data.Config.Base.MaxHp, bus);
            Enemies = new EnemyService(bus, Routes, Base, data.Config.Combat);
            Build = new BuildService(Grid, bus, data);
            Combat = new CombatService(bus, Enemies, Build, data.Config.Combat, random);
            Waves = new WaveService(waveSet, map.Spawns, data, Enemies, bus);
        }

        public MapDefinition Map { get; }

        public IEventBus Events { get; }

        public IGameRandom Random { get; }

        public GridMap Grid { get; }

        public RouteService Routes { get; }

        public BaseHealth Base { get; }

        public EnemyService Enemies { get; }

        public BuildService Build { get; }

        public CombatService Combat { get; }

        public WaveService Waves { get; }

        public BattleOutcome Outcome { get; private set; }

        public bool IsOver => Outcome != BattleOutcome.None;

        /// <summary>Total simulated seconds (pauses excluded).</summary>
        public float ElapsedTime { get; private set; }

        /// <summary>Broadcasts the initial state. Call once, after the views have subscribed.</summary>
        public void Start()
        {
            Events.Publish(new BattleStarted { Session = this });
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

            ElapsedTime += deltaTime;
            Waves.Tick(deltaTime);
            Enemies.Tick(deltaTime);
            Combat.Tick(deltaTime);
            Enemies.RemoveDead();
            CheckOutcome();
        }

        public Enemy SpawnEnemy(string enemyId, string spawnId)
        {
            if (!_data.Enemies.TryGetValue(enemyId, out var definition))
            {
                throw new ArgumentException($"Unknown enemy '{enemyId}'.", nameof(enemyId));
            }

            return Enemies.Spawn(definition, spawnId);
        }

        private void CheckOutcome()
        {
            if (Base.IsDestroyed)
            {
                End(BattleOutcome.Defeat);
            }
            else if (Waves.AllWavesSpawned && Enemies.AliveCount == 0)
            {
                End(BattleOutcome.Victory);
            }
        }

        private void End(BattleOutcome outcome)
        {
            Outcome = outcome;
            Combat.Clear();
            Events.Publish(new BattleEnded { Outcome = outcome });
        }
    }
}
