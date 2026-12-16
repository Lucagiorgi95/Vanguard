using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Mathematics;
using Game.Core.Randomness;
using Game.Core.Towers;
using NUnit.Framework;
using Newtonsoft.Json.Linq;

namespace Game.Tests.Core
{
    public sealed class DamageCalculatorTests
    {
        private const float Tolerance = 0.0001f;
        private const float Cap = 0.9f;

        [Test]
        public void Physical_IsReducedByArmour()
        {
            Assert.AreEqual(5f, DamageCalculator.Mitigate(10f, DamageType.Physical, 0.5f, 0f, 0f, Cap), Tolerance);
        }

        [Test]
        public void ArmourBreak_LowersArmour()
        {
            Assert.AreEqual(7f, DamageCalculator.Mitigate(10f, DamageType.Physical, 0.5f, 0.2f, 0f, Cap), Tolerance);
            Assert.AreEqual(10f, DamageCalculator.Mitigate(10f, DamageType.Physical, 0.2f, 0.5f, 0f, Cap), Tolerance, "Armour never goes negative.");
        }

        [Test]
        public void Reduction_IsCapped()
        {
            Assert.AreEqual(1f, DamageCalculator.Mitigate(10f, DamageType.Physical, 0.99f, 0f, 0f, Cap), Tolerance);
            Assert.AreEqual(1f, DamageCalculator.Mitigate(10f, DamageType.Fire, 0f, 0f, 0.99f, Cap), Tolerance);
        }

        [Test]
        public void Elemental_IgnoresArmour_UsesMagicResist()
        {
            Assert.AreEqual(10f, DamageCalculator.Mitigate(10f, DamageType.Fire, 0.5f, 0f, 0f, Cap), Tolerance);
            Assert.AreEqual(7f, DamageCalculator.Mitigate(10f, DamageType.Ice, 0.5f, 0f, 0.3f, Cap), Tolerance);
        }
    }

    public sealed class StatusEffectsTests
    {
        private const float Tolerance = 0.0001f;

        private static StatusEffectDefinition Effect(StatusEffectType type, float magnitude, float duration)
        {
            return new StatusEffectDefinition { Type = type, Magnitude = magnitude, Duration = duration };
        }

        [Test]
        public void Slow_ReducesSpeed_AndStun_StopsIt()
        {
            var effects = new StatusEffects();
            effects.Apply(Effect(StatusEffectType.Slow, 0.4f, 1f));
            Assert.AreEqual(0.6f, effects.SpeedMultiplier, Tolerance);

            effects.Apply(Effect(StatusEffectType.Stun, 0f, 0.5f));
            Assert.AreEqual(0f, effects.SpeedMultiplier, Tolerance);
        }

        [Test]
        public void Reapplying_KeepsStrongestMagnitude_AndLongestDuration()
        {
            var effects = new StatusEffects();
            effects.Apply(Effect(StatusEffectType.Slow, 0.5f, 1f));
            effects.Apply(Effect(StatusEffectType.Slow, 0.2f, 3f));

            Assert.AreEqual(0.5f, effects.Magnitude(StatusEffectType.Slow), Tolerance);
            Assert.AreEqual(3f, effects.Remaining(StatusEffectType.Slow), Tolerance);
        }

        [Test]
        public void Poison_DealsDamageOnlyWhileActive_ThenExpires()
        {
            var effects = new StatusEffects();
            effects.Apply(Effect(StatusEffectType.Poison, 4f, 1f));

            effects.Tick(0.5f, out var first, out _);
            effects.Tick(1f, out var second, out _);
            effects.Tick(1f, out var third, out _);

            Assert.AreEqual(2f, first, Tolerance);
            Assert.AreEqual(2f, second, Tolerance, "Only the 0.5 s still active counts.");
            Assert.AreEqual(0f, third, Tolerance);
            Assert.IsFalse(effects.IsActive(StatusEffectType.Poison));
        }

        [Test]
        public void Burn_IsReportedSeparately()
        {
            var effects = new StatusEffects();
            effects.Apply(Effect(StatusEffectType.Burn, 6f, 2f));

            effects.Tick(0.5f, out var poison, out var burn);

            Assert.AreEqual(0f, poison, Tolerance);
            Assert.AreEqual(3f, burn, Tolerance);
        }
    }

    /// <summary>Shared set-up: test map m1 (road along y = 3), seeded random, data editable before loading.</summary>
    public abstract class SessionFixture
    {
        protected const float Tolerance = 0.0001f;

        /// <summary>Free ground next to the road, 1 cell above it.</summary>
        protected static readonly GridCoord TowerCell = new GridCoord(2, 4);

        protected EventBus Bus { get; private set; }

        protected BattleSession Session { get; private set; }

        /// <param name="deck">Card ids of the deck; null = the starter deck of the test data.</param>
        protected void CreateSession(System.Action<TestData> edit = null, string[] deck = null, int seed = 7, Dictionary<string, int> levels = null)
        {
            var data = TestData.Valid();
            edit?.Invoke(data);
            var result = data.Load();
            Assert.IsTrue(result.Succeeded, result.Report.ToString());
            Data = result.Data;
            Bus = new EventBus();
            List<CardDefinition> cards = null;
            if (deck != null)
            {
                cards = new List<CardDefinition>();
                foreach (var id in deck)
                {
                    cards.Add(result.Data.Cards[id]);
                }
            }

            var cardLevels = levels == null ? null : new Game.Core.Collection.CardLevels(levels, result.Data.Config.Collection);
            Session = new BattleSession(result.Data, result.Data.Maps["m1"], Bus, new SeededRandom(seed), cards, cardLevels);
        }

        protected GameData Data { get; private set; }

        [TearDown]
        public void DisposeSession()
        {
            Session?.Dispose();
        }

        protected void Run(float seconds, float step = 0.05f)
        {
            for (var t = 0f; t < seconds - 0.0001f; t += step)
            {
                Session.Tick(step);
            }
        }

        protected static JObject GunLevel(TestData data, int level)
        {
            return (JObject)data.Towers["towers"][0]["levels"][level - 1];
        }
    }

    public sealed class BuildServiceTests : SessionFixture
    {
        [SetUp]
        public void SetUp()
        {
            CreateSession();
        }

        [Test]
        public void OnlyFreeGround_IsBuildable()
        {
            var build = Session.Build;
            Assert.AreEqual(PlacementResult.Ok, build.CanPlace(TowerCell));
            Assert.AreEqual(PlacementResult.NotBuildable, build.CanPlace(new GridCoord(1, 3)), "road");
            Assert.AreEqual(PlacementResult.NotBuildable, build.CanPlace(new GridCoord(2, 1)), "obstacle");
            Assert.AreEqual(PlacementResult.NotBuildable, build.CanPlace(new GridCoord(5, 3)), "base");
            Assert.AreEqual(PlacementResult.OutOfBounds, build.CanPlace(new GridCoord(6, 0)));
        }

        [Test]
        public void Place_OccupiesTheCell_AndPublishes()
        {
            var placed = new List<TowerPlaced>();
            Bus.Subscribe<TowerPlaced>(placed.Add);

            var tower = Session.Build.Place("gun", 1, TowerCell);

            Assert.AreEqual(1, placed.Count);
            Assert.AreSame(tower, placed[0].Tower);
            Assert.AreEqual(PlacementResult.Occupied, Session.Build.CanPlace(TowerCell));
            Assert.IsTrue(Session.Build.TryGetTowerAt(TowerCell, out var found));
            Assert.AreSame(tower, found);
            Assert.AreEqual(TargetPriority.First, tower.Priority);
            Assert.AreEqual(5f, tower.Stats.Damage, Tolerance);
        }

        [Test]
        public void InvalidPlacement_Throws()
        {
            Assert.Throws<System.InvalidOperationException>(() => Session.Build.Place("gun", 1, new GridCoord(1, 3)));
            Assert.Throws<System.ArgumentException>(() => Session.Build.Place("ghost", 1, TowerCell));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Session.Build.Place("gun", 3, TowerCell));
        }

        [Test]
        public void Remove_FreesTheCell()
        {
            var tower = Session.Build.Place("gun", 1, TowerCell);

            Session.Build.Remove(tower);

            Assert.AreEqual(PlacementResult.Ok, Session.Build.CanPlace(TowerCell));
            Assert.AreEqual(0, Session.Build.Towers.Count);
        }
    }

    public sealed class TargetSelectorTests : SessionFixture
    {
        private Enemy _ahead;
        private Enemy _behind;

        [SetUp]
        public void SetUp()
        {
            CreateSession();

            // Grunt (10 HP) walks 1 cell; then a tank (100 HP) spawns behind it.
            _ahead = Session.SpawnEnemy("grunt", "west");
            Run(0.5f);
            _behind = Session.SpawnEnemy("tank", "west");
        }

        private Enemy Select(TargetPriority priority, Vec2 origin, TargetLayer layer = TargetLayer.Ground)
        {
            return TargetSelector.Select(origin, 10f, layer, priority, Session.Enemies.Active);
        }

        [Test]
        public void First_IsClosestToTheBase()
        {
            Assert.AreSame(_ahead, Select(TargetPriority.First, new Vec2(2f, 4f)));
        }

        [Test]
        public void Last_IsFurthestFromTheBase()
        {
            Assert.AreSame(_behind, Select(TargetPriority.Last, new Vec2(2f, 4f)));
        }

        [Test]
        public void Strongest_HasMostHp()
        {
            Assert.AreSame(_behind, Select(TargetPriority.Strongest, new Vec2(5f, 4f)));
        }

        [Test]
        public void Closest_IsNearestToTheTower()
        {
            Assert.AreSame(_behind, Select(TargetPriority.Closest, new Vec2(0f, 4f)));
            Assert.AreSame(_ahead, Select(TargetPriority.Closest, new Vec2(2f, 4f)));
        }

        [Test]
        public void AirTowers_IgnoreGroundEnemies()
        {
            Assert.IsNull(Select(TargetPriority.First, new Vec2(2f, 4f), TargetLayer.Air));
            Assert.IsNotNull(Select(TargetPriority.First, new Vec2(2f, 4f), TargetLayer.Both));
        }

        [Test]
        public void EnemiesOutOfRange_AreIgnored()
        {
            Assert.IsNull(TargetSelector.Select(new Vec2(5f, 0f), 2f, TargetLayer.Ground, TargetPriority.First, Session.Enemies.Active));
        }

        [Test]
        public void Ties_GoToTheOlderEnemy()
        {
            var twin = Session.SpawnEnemy("tank", "west");

            Assert.AreSame(_behind, Select(TargetPriority.Last, new Vec2(2f, 4f)));
            Assert.AreNotSame(twin, Select(TargetPriority.Last, new Vec2(2f, 4f)));
        }
    }

    public sealed class CombatServiceTests : SessionFixture
    {
        [Test]
        public void Tower_ShootsEnemiesInRange_UntilTheyDie()
        {
            CreateSession();
            var killed = new List<EnemyKilled>();
            Bus.Subscribe<EnemyKilled>(killed.Add);
            var tower = Session.Build.Place("gun", 1, TowerCell);
            var grunt = Session.SpawnEnemy("grunt", "west");

            Run(1.5f); // In range from x ≈ 0.27: shots at ~0.15 s and ~1.15 s, 5 damage each.

            Assert.IsFalse(grunt.IsAlive);
            Assert.AreEqual(1, killed.Count);
            Assert.AreEqual(tower.Id, killed[0].SourceTowerId);
            Assert.AreEqual(1, killed[0].Exp);
            Assert.AreEqual(0, Session.Enemies.Active.Count, "Dead enemies are removed.");
            Assert.AreEqual(10, Session.Base.Current);
        }

        [Test]
        public void NoTarget_NoShot_AndNoBankedShots()
        {
            CreateSession();
            var fired = 0;
            Bus.Subscribe<ProjectileFired>(_ => fired++);
            Session.Build.Place("gun", 1, TowerCell);

            Run(5f);
            Assert.AreEqual(0, fired);

            Session.SpawnEnemy("tank", "west");
            Run(0.5f); // The tank enters range once, and the gun fires once per second.

            Assert.AreEqual(1, fired);
        }

        [Test]
        public void Armour_ReducesTowerDamage()
        {
            CreateSession();
            var damaged = new List<EnemyDamaged>();
            Bus.Subscribe<EnemyDamaged>(damaged.Add);
            Session.Build.Place("gun", 1, TowerCell);
            var tank = Session.SpawnEnemy("tank", "west");

            Run(0.5f);

            Assert.AreEqual(1, damaged.Count);
            Assert.AreEqual(2.5f, damaged[0].Amount, Tolerance); // 5 × (1 − 0.5).
            Assert.AreEqual(97.5f, tank.Hp, Tolerance);
        }

        [Test]
        public void Splash_HitsEveryEnemyInTheRadius()
        {
            CreateSession(data => GunLevel(data, 1)["splashRadius"] = 1);
            Session.Build.Place("gun", 1, TowerCell);
            var a = Session.SpawnEnemy("grunt", "west");
            var b = Session.SpawnEnemy("grunt", "west");

            Run(0.3f);

            Assert.AreEqual(5f, a.Hp, Tolerance);
            Assert.AreEqual(5f, b.Hp, Tolerance);
        }

        [Test]
        public void SingleTarget_HitsOnlyTheTarget()
        {
            CreateSession();
            Session.Build.Place("gun", 1, TowerCell);
            var a = Session.SpawnEnemy("grunt", "west");
            var b = Session.SpawnEnemy("grunt", "west");

            Run(0.3f);

            Assert.AreEqual(5f, a.Hp, Tolerance, "First priority, tie -> older enemy.");
            Assert.AreEqual(10f, b.Hp, Tolerance);
        }

        [Test]
        public void CriticalHits_MultiplyDamage()
        {
            CreateSession(data =>
            {
                GunLevel(data, 1)["critChance"] = 1;
                GunLevel(data, 1)["critMultiplier"] = 2;
            });
            var damaged = new List<EnemyDamaged>();
            Bus.Subscribe<EnemyDamaged>(damaged.Add);
            Session.Build.Place("gun", 1, TowerCell);
            var grunt = Session.SpawnEnemy("grunt", "west");

            Run(0.3f);

            Assert.IsTrue(damaged[0].IsCritical);
            Assert.AreEqual(10f, damaged[0].Amount, Tolerance);
            Assert.IsFalse(grunt.IsAlive);
        }

        [Test]
        public void HitEffects_AreApplied()
        {
            CreateSession(data => GunLevel(data, 1)["effects"] = JArray.Parse("[ { 'type': 'slow', 'magnitude': 0.5, 'duration': 2 } ]"));
            Session.Build.Place("gun", 1, TowerCell);
            var tank = Session.SpawnEnemy("tank", "west");

            Run(0.5f);

            Assert.IsTrue(tank.Statuses.IsActive(StatusEffectType.Slow));
            Assert.AreEqual(0.5f, tank.CurrentSpeed, Tolerance);
        }

        [Test]
        public void Poison_KillsWithoutASourceTower()
        {
            CreateSession(data =>
            {
                GunLevel(data, 1)["damage"] = 0.01;
                GunLevel(data, 1)["damageType"] = "poison";
                GunLevel(data, 1)["effects"] = JArray.Parse("[ { 'type': 'poison', 'magnitude': 20, 'duration': 5 } ]");
            });
            var killed = new List<EnemyKilled>();
            Bus.Subscribe<EnemyKilled>(killed.Add);
            Session.Build.Place("gun", 1, TowerCell);
            Session.SpawnEnemy("grunt", "west");

            Run(1f);

            Assert.AreEqual(1, killed.Count);
            Assert.AreEqual(EnemyService.NoSourceTower, killed[0].SourceTowerId);
        }

        [Test]
        public void Priority_CanBeChangedAtRuntime()
        {
            CreateSession();
            var ahead = Session.SpawnEnemy("grunt", "west");
            Run(0.1f);
            var behind = Session.SpawnEnemy("tank", "west");

            // From [1,4] both enemies are in range at once; the default (First) would pick the grunt.
            var tower = Session.Build.Place("gun", 1, new GridCoord(1, 4));
            tower.Priority = TargetPriority.Strongest;

            Run(0.3f);

            Assert.AreEqual(10f, ahead.Hp, Tolerance);
            Assert.Less(behind.Hp, 100f);
            Assert.AreEqual(behind.Id, tower.CurrentTargetId);
        }
    }
}
