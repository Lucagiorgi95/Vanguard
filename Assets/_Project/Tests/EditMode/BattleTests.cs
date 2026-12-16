using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Mathematics;
using Game.Core.Randomness;
using NUnit.Framework;

namespace Game.Tests.Core
{
    public sealed class RouteTests
    {
        private const float Tolerance = 0.0001f;

        private static Route LShape()
        {
            // (0,0) -> (0,2) -> (2,2): total length 4.
            return new Route(new[] { new GridCoord(0, 0), new GridCoord(0, 1), new GridCoord(0, 2), new GridCoord(1, 2), new GridCoord(2, 2) });
        }

        [Test]
        public void TotalLength_IsTheNumberOfSteps()
        {
            Assert.AreEqual(4f, LShape().TotalLength, Tolerance);
        }

        [Test]
        public void Sample_InterpolatesAlongSegments()
        {
            LShape().Sample(2.5f, out var position, out var direction);

            Assert.AreEqual(0.5f, position.X, Tolerance);
            Assert.AreEqual(2f, position.Y, Tolerance);
            Assert.AreEqual(new Vec2(1f, 0f), direction);
        }

        [Test]
        public void Sample_ClampsAtBothEnds()
        {
            var route = LShape();

            route.Sample(-3f, out var start, out _);
            route.Sample(99f, out var end, out var endDirection);

            Assert.AreEqual(new Vec2(0f, 0f), start);
            Assert.AreEqual(new Vec2(2f, 2f), end);
            Assert.AreEqual(new Vec2(1f, 0f), endDirection);
        }
    }

    public sealed class BaseHealthTests
    {
        [Test]
        public void Damage_ReducesHpAndPublishesChange()
        {
            var bus = new EventBus();
            var events = new List<BaseHealthChanged>();
            bus.Subscribe<BaseHealthChanged>(events.Add);
            var health = new BaseHealth(10, bus);

            health.ApplyDamage(3);

            Assert.AreEqual(7, health.Current);
            Assert.AreEqual(1, events.Count);
            Assert.AreEqual(-3, events[0].Delta);
        }

        [Test]
        public void LethalDamage_ClampsAtZeroAndPublishesDestroyedOnce()
        {
            var bus = new EventBus();
            var destroyed = 0;
            bus.Subscribe<BaseDestroyed>(_ => destroyed++);
            var health = new BaseHealth(5, bus);

            var lost = health.ApplyDamage(8);
            health.ApplyDamage(2);

            Assert.AreEqual(5, lost);
            Assert.AreEqual(0, health.Current);
            Assert.IsTrue(health.IsDestroyed);
            Assert.AreEqual(1, destroyed);
        }

        [Test]
        public void NegativeDamage_Throws()
        {
            var health = new BaseHealth(5, new EventBus());

            Assert.Throws<System.ArgumentOutOfRangeException>(() => health.ApplyDamage(-1));
        }
    }

    public sealed class BattleSessionTests
    {
        private const float Tolerance = 0.0001f;

        private GameData _data;
        private EventBus _bus;
        private BattleSession _session;

        [SetUp]
        public void SetUp()
        {
            var result = TestData.Valid().Load();
            Assert.IsTrue(result.Succeeded, result.Report.ToString());
            _data = result.Data;
            _bus = new EventBus();
            _session = new BattleSession(_data, _data.Maps["m1"], _bus, new SeededRandom(1));
        }

        [Test]
        public void Start_PublishesInitialBaseHp()
        {
            BaseHealthChanged? received = null;
            _bus.Subscribe<BaseHealthChanged>(e => received = e);

            _session.Start();

            Assert.IsTrue(received.HasValue);
            Assert.AreEqual(10, received.Value.Current);
            Assert.AreEqual(0, received.Value.Delta);
        }

        [Test]
        public void Route_GoesFromSpawnToBase()
        {
            Assert.IsTrue(_session.Routes.TryGetRoute("west", out var route));
            Assert.AreEqual(new Vec2(0f, 3f), route.Start);
            Assert.AreEqual(new Vec2(5f, 3f), route.End);
            Assert.AreEqual(5f, route.TotalLength, Tolerance);
        }

        [Test]
        public void Enemy_MovesAtItsSpeed()
        {
            var enemy = _session.SpawnEnemy("grunt", "west");

            _session.Tick(0.5f); // speed 2 cells/s -> 1 cell.

            Assert.AreEqual(1f, enemy.Distance, Tolerance);
            Assert.AreEqual(new Vec2(1f, 3f), enemy.Position);
            Assert.AreEqual(4f, enemy.RemainingDistance, Tolerance);
        }

        [Test]
        public void Enemy_ReachingTheBase_DamagesItAndIsRemoved()
        {
            var reached = new List<EnemyReachedBase>();
            var removed = new List<EnemyRemoved>();
            _bus.Subscribe<EnemyReachedBase>(reached.Add);
            _bus.Subscribe<EnemyRemoved>(removed.Add);
            var enemy = _session.SpawnEnemy("grunt", "west");

            _session.Tick(2.4f); // 4.8 cells: not there yet.
            Assert.AreEqual(10, _session.Base.Current);

            _session.Tick(0.2f); // 5.2 cells: arrived.

            Assert.AreEqual(7, _session.Base.Current); // baseDamage 3.
            Assert.AreEqual(1, reached.Count);
            Assert.AreEqual(enemy.Id, removed[0].EnemyId);
            Assert.AreEqual(EnemyRemovalReason.ReachedBase, removed[0].Reason);
            Assert.AreEqual(0, _session.Enemies.Active.Count);
            Assert.IsFalse(_session.Enemies.TryGet(enemy.Id, out _));
        }

        [Test]
        public void EnoughLeaks_DestroyTheBase_AndStopTheSimulation()
        {
            var destroyed = 0;
            _bus.Subscribe<BaseDestroyed>(_ => destroyed++);

            for (var i = 0; i < 4; i++)
            {
                _session.SpawnEnemy("grunt", "west");
            }

            _session.Tick(10f); // 4 x 3 damage > 10 HP.

            Assert.IsTrue(_session.IsOver);
            Assert.AreEqual(0, _session.Base.Current);
            Assert.AreEqual(1, destroyed);

            var late = _session.SpawnEnemy("grunt", "west");
            _session.Tick(1f);
            Assert.AreEqual(0f, late.Distance, Tolerance, "Nothing moves once the battle is lost.");
        }

        [Test]
        public void EnemyIds_AreUnique()
        {
            var a = _session.SpawnEnemy("grunt", "west");
            var b = _session.SpawnEnemy("grunt", "west");

            Assert.AreNotEqual(a.Id, b.Id);
        }

        [Test]
        public void UnknownEnemyOrSpawn_Throws()
        {
            Assert.Throws<System.ArgumentException>(() => _session.SpawnEnemy("ghost", "west"));
            Assert.Throws<System.InvalidOperationException>(() => _session.SpawnEnemy("grunt", "nowhere"));
        }

        [Test]
        public void Clear_RemovesEveryEnemy()
        {
            var removed = 0;
            _bus.Subscribe<EnemyRemoved>(_ => removed++);
            _session.SpawnEnemy("grunt", "west");
            _session.SpawnEnemy("grunt", "west");

            _session.Enemies.Clear();

            Assert.AreEqual(2, removed);
            Assert.AreEqual(0, _session.Enemies.Active.Count);
        }
    }
}
