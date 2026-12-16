using System.Collections.Generic;
using Game.Core.Battle;
using NUnit.Framework;

namespace Game.Tests.Core
{
    /// <summary>
    /// Test wave set "w1": first wave after 30 s (2 grunts, 1 s apart), then 3 s pause,
    /// wave 2 = 1 grunt after 0.5 s with hpMultiplier 2 and hpGrowthPerWave 0.5.
    /// </summary>
    public sealed class WaveServiceTests : SessionFixture
    {
        private List<WaveStarted> _started;
        private List<WaveSpawningFinished> _finished;
        private List<BattleEnded> _ended;

        [SetUp]
        public void SetUp()
        {
            CreateSession();
            _started = new List<WaveStarted>();
            _finished = new List<WaveSpawningFinished>();
            _ended = new List<BattleEnded>();
            Bus.Subscribe<WaveStarted>(_started.Add);
            Bus.Subscribe<WaveSpawningFinished>(_finished.Add);
            Bus.Subscribe<BattleEnded>(_ended.Add);
        }

        [Test]
        public void FirstWave_StartsAfterTheDelay()
        {
            Run(29.9f, 0.1f);
            Assert.AreEqual(WavePhase.Countdown, Session.Waves.Phase);
            Assert.AreEqual(0, Session.Enemies.Active.Count);

            Run(0.2f, 0.1f);

            Assert.AreEqual(1, _started.Count);
            Assert.AreEqual(1, _started[0].Number);
            Assert.AreEqual(2, _started[0].Total);
            Assert.IsFalse(_started[0].CalledEarly);
            Assert.AreEqual(1, Session.Enemies.Active.Count, "The first enemy spawns on the wave's first frame.");
        }

        [Test]
        public void Groups_SpawnAtTheirInterval_ThenTheNextCountdownStarts()
        {
            Run(30.5f, 0.1f);
            Assert.AreEqual(1, Session.Enemies.Active.Count);
            Assert.AreEqual(WavePhase.Spawning, Session.Waves.Phase);

            Run(0.6f, 0.1f); // t = 31.1: second grunt.

            Assert.AreEqual(2, Session.Enemies.Active.Count);
            Assert.AreEqual(1, _finished.Count);
            Assert.IsFalse(_finished[0].WasLast);
            Assert.AreEqual(WavePhase.Countdown, Session.Waves.Phase);
            Assert.AreEqual(3f, Session.Waves.CountdownRemaining, 0.11f);
        }

        [Test]
        public void LaterWaves_AreScaled()
        {
            Assert.AreEqual(1f, WaveService.HpMultiplier(Session.Waves.WaveSet, 0), Tolerance);
            Assert.AreEqual(3f, WaveService.HpMultiplier(Session.Waves.WaveSet, 1), Tolerance); // (1 + 0.5) × 2.

            Session.Waves.CallNextWaveEarly();
            Run(1.1f, 0.1f);
            Session.Waves.CallNextWaveEarly();
            Run(0.6f, 0.1f);

            var last = Session.Enemies.Active[Session.Enemies.Active.Count - 1];
            Assert.AreEqual(30f, last.MaxHp, Tolerance);
            Assert.AreEqual(30f, last.Hp, Tolerance);
        }

        [Test]
        public void CallingEarly_GrantsExpForTheSkippedSeconds()
        {
            Run(9.95f); // 20.05 s left, 1 EXP per whole second.
            Assert.AreEqual(20, Session.Waves.EarlyCallBonus);

            var bonus = Session.Waves.CallNextWaveEarly();

            Assert.AreEqual(20, bonus);
            Assert.AreEqual(1, _started.Count);
            Assert.IsTrue(_started[0].CalledEarly);
            Assert.AreEqual(20, _started[0].BonusExp);
            Assert.AreEqual(1, Session.Enemies.Active.Count);
        }

        [Test]
        public void CallingEarly_IsRefusedWhileAWaveIsSpawning()
        {
            Session.Waves.CallNextWaveEarly();

            Assert.IsFalse(Session.Waves.CanCallEarly);
            Assert.AreEqual(-1, Session.Waves.CallNextWaveEarly());
            Assert.AreEqual(1, _started.Count);
        }

        [Test]
        public void Victory_WhenEveryWaveHasSpawned_AndNoEnemyIsLeft()
        {
            // No towers: all 3 grunts leak (3 damage each) and the 10 HP base survives with 1.
            Run(60f, 0.1f);

            Assert.AreEqual(BattleOutcome.Victory, Session.Outcome);
            Assert.AreEqual(1, Session.Base.Current);
            Assert.AreEqual(1, _ended.Count);
            Assert.AreEqual(BattleOutcome.Victory, _ended[0].Outcome);
            Assert.IsTrue(_finished[_finished.Count - 1].WasLast);
        }

        [Test]
        public void NoVictory_WhileEnemiesAreAlive()
        {
            Session.Waves.CallNextWaveEarly();
            Run(1.1f, 0.1f);
            Session.Waves.CallNextWaveEarly();
            Run(0.6f, 0.1f);

            Assert.IsTrue(Session.Waves.AllWavesSpawned);
            Assert.AreEqual(BattleOutcome.None, Session.Outcome);
        }
    }
}
