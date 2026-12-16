using System;
using System.Collections.Generic;
using Game.Core.Abilities;
using Game.Core.Cards;
using Game.Core.Collection;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Mathematics;
using Game.Core.Paths;
using Game.Core.Progression;
using Game.Core.Randomness;
using Game.Core.Towers;

namespace Game.Core.Battle
{
    /// <summary>
    /// One battle on one map: owns grid, routes, base, enemies, towers, projectiles and waves.
    /// The presentation layer calls <see cref="Tick"/> with the (scaled) frame time and draws the state.
    /// Tick order: waves spawn → enemies take damage over time and move → towers fire and projectiles land
    /// → dead enemies leave → victory check.
    /// The simulation does not advance while a card offer is open or a card waits to be placed.
    /// Dispose the session when the battle scene closes: it unsubscribes from the shared event bus.
    /// </summary>
    public sealed class BattleSession : IDisposable
    {
        private readonly GameData _data;

        /// <param name="deck">The battle deck (level-up cards, abilities, Mega); null = config.starterDeck.</param>
        /// <param name="levels">Permanent card levels; null = every card at level 1.</param>
        public BattleSession(
            GameData data,
            MapDefinition map,
            IEventBus bus,
            IGameRandom random,
            IReadOnlyList<CardDefinition> deck = null,
            CardLevels levels = null)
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
            Enemies = new EnemyService(bus, Routes, Base, data.Config.Combat, data.Enemies);
            Upgrades = new UpgradeService(bus);
            Build = new BuildService(Grid, bus, data, Upgrades);
            Merge = new MergeService(Build, bus);
            Paths = new PathService(Grid, Routes, Build, Enemies, bus);
            Combat = new CombatService(bus, Enemies, Build, data.Config.Combat, random);
            Waves = new WaveService(waveSet, map.Spawns, data, Enemies, bus);
            Experience = new ExperienceService(data.Config.Experience, bus);
            Deck = deck ?? StarterDeck(data);
            Levels = levels ?? new CardLevels(null, data.Config.Collection);
            foreach (var card in Deck)
            {
                if (CardService.PlacesTower(card) && card.Tower != null)
                {
                    Upgrades.SetTowerPower(card.Tower, Levels.PowerOf(card.Id));
                }
            }

            Cards = new CardService(data, Deck, random, bus, Upgrades, Build, Paths, Levels, Experience);
            Abilities = new AbilityService(Deck, Levels, Enemies, Upgrades, Build, Base, bus);
        }

        public GameData Data => _data;

        public MapDefinition Map { get; }

        public IEventBus Events { get; }

        public IGameRandom Random { get; }

        public GridMap Grid { get; }

        public RouteService Routes { get; }

        public BaseHealth Base { get; }

        public EnemyService Enemies { get; }

        public BuildService Build { get; }

        public UpgradeService Upgrades { get; }

        public MergeService Merge { get; }

        public PathService Paths { get; }

        public ExperienceService Experience { get; }

        public CardService Cards { get; }

        public AbilityService Abilities { get; }

        public IReadOnlyList<CardDefinition> Deck { get; }

        public CardLevels Levels { get; }

        public CombatService Combat { get; }

        public WaveService Waves { get; }

        public BattleOutcome Outcome { get; private set; }

        public bool IsOver => Outcome != BattleOutcome.None;

        /// <summary>True while the player must choose or place a card: the simulation waits.</summary>
        public bool IsWaitingForPlayer => Cards.IsBlocking;

        /// <summary>Total simulated seconds (pauses excluded).</summary>
        public float ElapsedTime { get; private set; }

        /// <summary>Broadcasts the initial state. Call once, after the views have subscribed.</summary>
        public void Start()
        {
            Events.Publish(new BattleStarted { Session = this });
            Base.PublishState();
            Experience.PublishState();
            Cards.GrantPicks(_data.Config.Experience.StartingPicks);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), deltaTime, "Time cannot flow backwards.");
            }

            if (IsOver || IsWaitingForPlayer)
            {
                return;
            }

            ElapsedTime += deltaTime;
            Waves.Tick(deltaTime);
            Abilities.Tick(deltaTime);
            Upgrades.Tick(deltaTime);
            Enemies.Tick(deltaTime);
            Combat.Tick(deltaTime);
            Enemies.RemoveDead();
            CheckOutcome();
        }

        /// <summary>Uses ability <paramref name="slot"/> (0 = key 1). Not while a card is pending or after the end.</summary>
        public bool UseAbility(int slot, Vec2 target)
        {
            return !IsOver && !IsWaitingForPlayer && Abilities.Use(slot, target);
        }

        public Enemy SpawnEnemy(string enemyId, string spawnId)
        {
            if (!_data.Enemies.TryGetValue(enemyId, out var definition))
            {
                throw new ArgumentException($"Unknown enemy '{enemyId}'.", nameof(enemyId));
            }

            return Enemies.Spawn(definition, spawnId);
        }

        public void Dispose()
        {
            Experience.Dispose();
            Cards.Dispose();
        }

        public static List<CardDefinition> StarterDeck(GameData data)
        {
            var deck = new List<CardDefinition>();
            foreach (var id in data.Config.StarterDeck)
            {
                if (data.Cards.TryGetValue(id, out var card))
                {
                    deck.Add(card);
                }
            }

            return deck;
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
