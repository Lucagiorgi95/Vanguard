using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Core.Battle;
using Game.Core.Collection;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Simulation;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Game.Tests.Core
{
    /// <summary>M6 enemy abilities: split on death, summons, healing aura, control resistance, boss flag.</summary>
    public sealed class EnemyAbilityTests : SessionFixture
    {
        private static void AddEnemy(TestData data, string json)
        {
            ((JArray)data.Enemies["enemies"]).Add(JObject.Parse(json));
        }

        [Test]
        public void Split_SpawnsChildrenOnTheParentsRoute_WhenItDies()
        {
            CreateSession(data => AddEnemy(data,
                "{ 'id': 'blob', 'nameKey': 'enemy.grunt', 'model': 'm', 'maxHp': 10, 'speed': 1, 'baseDamage': 1, 'exp': 1, 'split': { 'enemy': 'grunt', 'count': 2 } }"));
            var spawned = new List<EnemySpawned>();
            Bus.Subscribe<EnemySpawned>(spawned.Add);
            var blob = Session.SpawnEnemy("blob", "west");
            Run(1f);
            var distance = blob.Distance;

            Session.Enemies.ApplyDamage(blob, 100f, DamageType.Physical, false, EnemyService.NoSourceTower);
            Session.Tick(0.001f);

            var children = Session.Enemies.Active.Where(e => e.IsAlive).ToList();
            Assert.AreEqual(2, children.Count);
            Assert.IsTrue(children.All(e => e.Definition.Id == "grunt"));
            Assert.IsTrue(children.All(e => e.Distance <= distance + 0.1f), "Children start where the parent died, or behind it.");
            Assert.AreEqual(2, spawned.Count(e => e.IsSummoned));
        }

        [Test]
        public void Summoner_SpawnsEveryInterval()
        {
            CreateSession(data => AddEnemy(data,
                "{ 'id': 'queen', 'nameKey': 'enemy.grunt', 'model': 'm', 'maxHp': 1000, 'speed': 0.1, 'baseDamage': 1, 'exp': 1, 'boss': true, 'summon': { 'enemy': 'bird', 'count': 2, 'interval': 2 } }"));
            Session.SpawnEnemy("queen", "west");

            Run(1.9f);
            Assert.AreEqual(1, Session.Enemies.Active.Count);
            Run(0.2f);
            Assert.AreEqual(3, Session.Enemies.Active.Count, "First summon after one interval.");
            Assert.AreEqual(2, Session.Enemies.Active.Count(e => e.Definition.Id == "bird"));
        }

        [Test]
        public void Healer_RestoresHpOfNearbyEnemies()
        {
            CreateSession(data => AddEnemy(data,
                "{ 'id': 'priest', 'nameKey': 'enemy.grunt', 'model': 'm', 'maxHp': 100, 'speed': 0.1, 'baseDamage': 1, 'exp': 1, 'heal': { 'radius': 2, 'amount': 7, 'interval': 1 } }"));
            var healed = new List<EnemyHealed>();
            Bus.Subscribe<EnemyHealed>(healed.Add);
            var priest = Session.SpawnEnemy("priest", "west");
            var tank = Session.SpawnEnemy("tank", "west");
            tank.Statuses.Apply(new StatusEffectDefinition { Type = StatusEffectType.Stun, Duration = 10f });
            Session.Enemies.ApplyDamage(tank, 40f, DamageType.Fire, false, EnemyService.NoSourceTower);
            Session.Enemies.ApplyDamage(priest, 3f, DamageType.Fire, false, EnemyService.NoSourceTower);

            Run(1.05f);

            Assert.AreEqual(67f, tank.Hp, Tolerance, "60 + 7.");
            Assert.AreEqual(100f, priest.Hp, Tolerance, "Heals itself too, capped at max HP.");
            Assert.AreEqual(2, healed.Count);
        }

        [Test]
        public void ControlResist_ShortensStunsAndWeakensSlows()
        {
            CreateSession(data =>
            {
                data.Enemies["enemies"][1]["controlResist"] = 0.5;
                GunLevel(data, 1)["effects"] = JArray.Parse("[ { 'type': 'slow', 'magnitude': 0.4, 'duration': 2 } ]");
            });
            Session.Build.Place("gun", 1, TowerCell);
            var tank = Session.SpawnEnemy("tank", "west");

            Run(0.3f);

            Assert.AreEqual(1f * (1f - 0.4f * 0.5f), tank.CurrentSpeed, Tolerance);
        }

        [Test]
        public void BossEvents_CarryTheBossFlag()
        {
            CreateSession(data => data.Enemies["enemies"][1]["boss"] = true);
            var spawned = new List<EnemySpawned>();
            var killed = new List<EnemyKilled>();
            Bus.Subscribe<EnemySpawned>(spawned.Add);
            Bus.Subscribe<EnemyKilled>(killed.Add);

            var tank = Session.SpawnEnemy("tank", "west");
            Session.Enemies.ApplyDamage(tank, 1000f, DamageType.Fire, false, EnemyService.NoSourceTower);

            Assert.IsTrue(spawned.Single().IsBoss);
            Assert.IsTrue(killed.Single().IsBoss);
        }
    }

    public sealed class ChainLightningTests : SessionFixture
    {
        [Test]
        public void Chain_JumpsToOtherEnemies_WithFalloff()
        {
            CreateSession(data =>
            {
                GunLevel(data, 1)["damageType"] = "electric";
                GunLevel(data, 1)["chainTargets"] = 2;
                GunLevel(data, 1)["chainRange"] = 3;
                GunLevel(data, 1)["chainFalloff"] = 0.5;
            });
            var chains = new List<ChainLightning>();
            Bus.Subscribe<ChainLightning>(chains.Add);
            Session.Build.Place("gun", 1, TowerCell);
            var a = Session.SpawnEnemy("tank", "west");
            var b = Session.SpawnEnemy("tank", "west");
            var c = Session.SpawnEnemy("tank", "west");

            Run(0.3f);

            Assert.AreEqual(95f, a.Hp, Tolerance, "First target: full damage (electric ignores armour).");
            Assert.AreEqual(97.5f, b.Hp, Tolerance, "First jump: x0.5.");
            Assert.AreEqual(98.75f, c.Hp, Tolerance, "Second jump: x0.25.");
            Assert.AreEqual(1, chains.Count);
            Assert.AreEqual(3, chains[0].Points.Count);
        }

        [Test]
        public void Chain_NeverHitsTheSameEnemyTwice()
        {
            CreateSession(data =>
            {
                GunLevel(data, 1)["chainTargets"] = 5;
                GunLevel(data, 1)["chainRange"] = 3;
            });
            Session.Build.Place("gun", 1, TowerCell);
            var a = Session.SpawnEnemy("tank", "west");
            var b = Session.SpawnEnemy("tank", "west");

            Run(0.3f);

            Assert.AreEqual(97.5f, a.Hp, Tolerance);
            Assert.AreEqual(97.5f, b.Hp, Tolerance);
        }
    }

    public sealed class ContentValidationTests
    {
        private static void AddEnemy(TestData data, string json)
        {
            ((JArray)data.Enemies["enemies"]).Add(JObject.Parse(json));
        }

        [Test]
        public void SplitIntoUnknownEnemy_IsAnError()
        {
            var data = TestData.Valid();
            data.Enemies["enemies"][0]["split"] = JObject.Parse("{ 'enemy': 'ghost', 'count': 2 }");

            var result = data.Load();

            Assert.IsFalse(result.Succeeded);
            StringAssert.Contains("ghost", result.Report.ToString());
        }

        [Test]
        public void SplitCycle_IsAnError()
        {
            var data = TestData.Valid();
            AddEnemy(data, "{ 'id': 'a', 'nameKey': 'enemy.grunt', 'model': 'm', 'maxHp': 10, 'speed': 1, 'baseDamage': 1, 'exp': 1, 'split': { 'enemy': 'b', 'count': 2 } }");
            AddEnemy(data, "{ 'id': 'b', 'nameKey': 'enemy.grunt', 'model': 'm', 'maxHp': 10, 'speed': 1, 'baseDamage': 1, 'exp': 1, 'split': { 'enemy': 'a', 'count': 2 } }");

            Assert.IsFalse(data.Load().Succeeded);
        }

        [Test]
        public void ChainWithSplash_IsAnError()
        {
            var data = TestData.Valid();
            var level = (JObject)data.Towers["towers"][0]["levels"][0];
            level["chainTargets"] = 2;
            level["chainRange"] = 2;
            level["splashRadius"] = 1;

            Assert.IsFalse(data.Load().Succeeded);
        }

        [Test]
        public void ControlResistOutOfRange_IsAnError()
        {
            var data = TestData.Valid();
            data.Enemies["enemies"][0]["controlResist"] = 1.5;

            Assert.IsFalse(data.Load().Succeeded);
        }

        [Test]
        public void TooFastSummons_AreAnError()
        {
            var data = TestData.Valid();
            data.Enemies["enemies"][0]["summon"] = JObject.Parse("{ 'enemy': 'bird', 'count': 1, 'interval': 0.1 }");

            Assert.IsFalse(data.Load().Succeeded);
        }
    }
}

namespace Game.Tests.Content
{
    /// <summary>The shipped content (chapter 1) against the M6 targets, played by the deterministic bot.</summary>
    public sealed class ShippedContentTests
    {
        private const int MinCards = 45;
        private const int MinTowers = 10;
        private const int ChapterMaps = 5;

        private static GameData Load()
        {
            var result = new DataLoader().Load(new DirectoryDataSource(Path.Combine(Application.streamingAssetsPath, "Data")));
            Assert.IsTrue(result.Succeeded, result.Report.ToString());
            return result.Data;
        }

        [Test]
        public void Content_MeetsTheMilestoneCounts()
        {
            var data = Load();

            Assert.GreaterOrEqual(data.Cards.Count, MinCards);
            Assert.GreaterOrEqual(data.Towers.Values.Count(t => !t.Mega), MinTowers);
            Assert.GreaterOrEqual(data.Enemies.Values.Count(e => e.Boss), 2);
            Assert.AreEqual(ChapterMaps, data.Chapters[0].Maps.Count);
        }

        [Test]
        public void Bot_WinsTheFirstMap_WithTheStarterDeck()
        {
            var data = Load();
            var deck = BattleSession.StarterDeck(data);

            var result = BattleSimulator.Run(data, data.FirstMap.Id, deck, null, 1);

            Assert.IsTrue(result.Victory, result.ToString());
        }

        [Test]
        public void Simulation_IsDeterministic()
        {
            var data = Load();
            var deck = BattleSession.StarterDeck(data);

            var first = BattleSimulator.Run(data, data.FirstMap.Id, deck, null, 3);
            var second = BattleSimulator.Run(data, data.FirstMap.Id, deck, null, 3);

            Assert.AreEqual(first.ToString(), second.ToString());
        }
    }
}
