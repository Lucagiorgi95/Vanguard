using System.Collections.Generic;
using System.Linq;
using Game.Core.Battle;
using Game.Core.Cards;
using Game.Core.Data;
using Game.Core.Grid;
using Game.Core.Progression;
using Game.Core.Towers;
using NUnit.Framework;

namespace Game.Tests.Core
{
    public sealed class ExperienceTests : SessionFixture
    {
        private List<LeveledUp> _levels;

        [SetUp]
        public void SetUp()
        {
            // A deck with one Upgrade card that can be taken any number of times keeps picks simple.
            CreateSession(deck: new[] { "c_range" });
            _levels = new List<LeveledUp>();
            Bus.Subscribe<LeveledUp>(_levels.Add);
        }

        [Test]
        public void ExpCurve_FollowsTheConfig()
        {
            var experience = Session.Experience;

            Assert.AreEqual(1, experience.Level);
            Assert.AreEqual(100, experience.ExpNeeded(1));
            Assert.AreEqual(110, experience.ExpNeeded(2));
            Assert.AreEqual(130, experience.ExpNeeded(4));
        }

        [Test]
        public void ReachingTheThreshold_LevelsUp_AndKeepsTheRest()
        {
            Session.Experience.Add(99);
            Assert.AreEqual(1, Session.Experience.Level);

            Session.Experience.Add(6);

            Assert.AreEqual(2, Session.Experience.Level);
            Assert.AreEqual(5, Session.Experience.ExpIntoLevel);
            Assert.AreEqual(110, Session.Experience.ExpForNextLevel);
            Assert.AreEqual(1, _levels.Count);
            Assert.AreEqual(2, _levels[0].Level);
        }

        [Test]
        public void BigGain_GrantsSeveralLevels_InOrder()
        {
            Session.Experience.Add(100 + 110 + 3);

            Assert.AreEqual(3, Session.Experience.Level);
            CollectionAssert.AreEqual(new[] { 2, 3 }, _levels.Select(l => l.Level));
            Assert.AreEqual(1, Session.Cards.PicksQueued, "One pick is shown, the second waits.");
            Assert.IsTrue(Session.Cards.HasOffer);
        }

        [Test]
        public void KilledEnemies_GiveTheirExp()
        {
            Session.Build.Place("gun", 1, TowerCell);
            Session.SpawnEnemy("grunt", "west");

            Run(1.5f);

            Assert.AreEqual(1, Session.Experience.TotalExp);
        }

        [Test]
        public void CallingAWaveEarly_GivesTheBonusExp()
        {
            var bonus = Session.Waves.CallNextWaveEarly();

            Assert.AreEqual(30, bonus); // 30 s skipped × 1 EXP/s.
            Assert.AreEqual(30, Session.Experience.TotalExp);
        }
    }

    public sealed class UpgradeTests : SessionFixture
    {
        [Test]
        public void Bonuses_AddUp_OnTheMatchingTowers()
        {
            CreateSession();
            var tower = Session.Build.Place("gun", 1, TowerCell);
            var cards = Data.Cards;

            Session.Upgrades.Apply(cards["c_dmg"]);
            Session.Upgrades.Apply(cards["c_dmg"]);
            Session.Upgrades.Apply(cards["c_range"]);
            Session.Upgrades.Apply(cards["c_crit"]);
            Session.Upgrades.Apply(cards["c_legend"]);

            var stats = tower.Stats;
            Assert.AreEqual(10f, stats.Damage, Tolerance);       // 5 × (1 + 0.5 + 0.5).
            Assert.AreEqual(3f, stats.Range, Tolerance);         // 2 × 1.5 (tag physical).
            Assert.AreEqual(0.5f, stats.CritChance, Tolerance);  // 0 + 0.5 (tower gun).
            Assert.AreEqual(0.5f, stats.FireInterval, Tolerance); // 1 s / (1 + 1).
            Assert.AreEqual(5f, tower.LevelData.Damage, Tolerance, "The data itself never changes.");
        }

        [Test]
        public void MaxStacks_StopsTheCard()
        {
            CreateSession();
            var card = Data.Cards["c_dmg"];

            Assert.IsTrue(Session.Upgrades.CanTake(card));
            Session.Upgrades.Apply(card);
            Session.Upgrades.Apply(card);

            Assert.IsFalse(Session.Upgrades.CanTake(card));
            Assert.AreEqual(2, Session.Upgrades.StacksOf("c_dmg"));
        }

        [Test]
        public void UpgradedDamage_ReachesTheEnemies()
        {
            CreateSession();
            var damaged = new List<EnemyDamaged>();
            Bus.Subscribe<EnemyDamaged>(damaged.Add);
            Session.Upgrades.Apply(Data.Cards["c_dmg"]);
            Session.Build.Place("gun", 1, TowerCell);
            Session.SpawnEnemy("grunt", "west");

            Run(0.3f);

            Assert.AreEqual(7.5f, damaged[0].Amount, Tolerance);
        }
    }

    public sealed class CardServiceTests : SessionFixture
    {
        private List<CardOfferOpened> _offers;

        private void Create(string[] deck = null, System.Action<TestData> edit = null, int seed = 7)
        {
            CreateSession(edit, deck, seed);
            _offers = new List<CardOfferOpened>();
            Bus.Subscribe<CardOfferOpened>(_offers.Add);
        }

        private int IndexOf(string cardId)
        {
            var offer = Session.Cards.CurrentOffer;
            for (var i = 0; i < offer.Count; i++)
            {
                if (offer[i].Id == cardId)
                {
                    return i;
                }
            }

            return -1;
        }

        [Test]
        public void Offer_HasDistinctCards_AndNeverZeroWeightOnes()
        {
            for (var seed = 0; seed < 40; seed++)
            {
                Create(seed: seed);
                Session.Cards.GrantPicks(1);

                var ids = Session.Cards.CurrentOffer.Select(c => c.Id).ToList();
                Assert.AreEqual(3, ids.Count);
                Assert.AreEqual(3, ids.Distinct().Count(), $"Duplicate in offer (seed {seed}).");
                CollectionAssert.DoesNotContain(ids, "c_legend");
                Session.Dispose();
            }
        }

        [Test]
        public void Rarity_WeightsDecideWhatCanBeOffered()
        {
            Create(edit: data =>
            {
                data.Config["cards"]["rarityWeights"]["rare"] = 0;
                data.Config["cards"]["rarityWeights"]["epic"] = 0;
            });

            Session.Cards.GrantPicks(1);

            CollectionAssert.AreEquivalent(new[] { "c_gun", "c_dmg" }, Session.Cards.CurrentOffer.Select(c => c.Id));
        }

        [Test]
        public void Rarity_HeavierWeights_AreOfferedMoreOften()
        {
            var counts = new Dictionary<string, int> { { "c_gun", 0 }, { "c_crit", 0 } };
            for (var seed = 0; seed < 200; seed++)
            {
                Create(deck: new[] { "c_gun", "c_crit" }, edit: data =>
                {
                    data.Config["cards"]["offerSize"] = 1;
                    data.Config["cards"]["rarityWeights"]["common"] = 9;
                }, seed: seed);
                Session.Cards.GrantPicks(1);
                counts[Session.Cards.CurrentOffer[0].Id]++;
                Session.Dispose();
            }

            // Expected 90% / 10%: allow a wide margin, the point is the direction.
            Assert.Greater(counts["c_gun"], 150);
            Assert.Greater(counts["c_crit"], 5);
        }

        [Test]
        public void OpenOffer_PausesTheBattle()
        {
            Create();
            var enemy = Session.SpawnEnemy("grunt", "west");
            Session.Cards.GrantPicks(1);

            Session.Tick(1f);

            Assert.IsTrue(Session.IsWaitingForPlayer);
            Assert.AreEqual(0f, enemy.Distance, Tolerance);
        }

        [Test]
        public void Reroll_DrawsAgain_UntilTheRerollsRunOut()
        {
            Create();
            Session.Cards.GrantPicks(1);

            Assert.IsTrue(Session.Cards.Reroll());
            Assert.IsTrue(Session.Cards.Reroll());
            Assert.IsFalse(Session.Cards.Reroll());

            Assert.AreEqual(0, Session.Cards.RerollsLeft);
            Assert.AreEqual(3, _offers.Count);
            Assert.IsTrue(_offers[2].IsReroll);
            Assert.AreEqual(3, Session.Cards.CurrentOffer.Count);
        }

        [Test]
        public void ChoosingAnUpgrade_AppliesIt_AndOpensTheNextPick()
        {
            Create(deck: new[] { "c_dmg", "c_range", "c_crit" });
            Session.Cards.GrantPicks(2);

            Session.Cards.Choose(IndexOf("c_dmg"));

            Assert.AreEqual(1, Session.Upgrades.StacksOf("c_dmg"));
            Assert.AreEqual(2, _offers.Count, "The queued pick opens right away.");
            Assert.AreEqual(0, Session.Cards.PicksQueued);
        }

        [Test]
        public void UpgradeAtMaxStacks_IsNoLongerOffered()
        {
            Create(deck: new[] { "c_dmg", "c_range" });
            Session.Cards.GrantPicks(3);
            Session.Cards.Choose(IndexOf("c_dmg"));
            Session.Cards.Choose(IndexOf("c_dmg"));

            CollectionAssert.AreEqual(new[] { "c_range" }, Session.Cards.CurrentOffer.Select(c => c.Id));
        }

        [Test]
        public void StructureCard_WaitsForACell_ThenPlacesATower()
        {
            Create(deck: new[] { "c_gun" });
            Session.Cards.GrantPicks(1);

            Session.Cards.Choose(0);
            Assert.AreEqual("c_gun", Session.Cards.PlacingCard.Id);
            Assert.IsTrue(Session.IsWaitingForPlayer);
            Assert.AreEqual(CardPlayResult.Invalid, Session.Cards.Play(new GridCoord(1, 3)), "Road.");

            var result = Session.Cards.Play(TowerCell);

            Assert.AreEqual(CardPlayResult.Placed, result);
            Assert.IsNull(Session.Cards.PlacingCard);
            Assert.IsFalse(Session.IsWaitingForPlayer);
            Assert.IsTrue(Session.Build.TryGetTowerAt(TowerCell, out var tower));
            Assert.AreEqual(1, tower.Level);
        }

        [Test]
        public void StructureCard_OnTheSameTowerType_RaisesItsLevel()
        {
            Create(deck: new[] { "c_gun" });
            var tower = Session.Build.Place("gun", 1, TowerCell);
            Session.Cards.GrantPicks(2);
            Session.Cards.Choose(0);

            Assert.AreEqual(CardPlayResult.Upgraded, Session.Cards.Play(TowerCell));
            Assert.AreEqual(2, tower.Level);

            Session.Cards.Choose(0);
            Assert.AreEqual(CardPlayResult.Invalid, Session.Cards.CheckPlay(TowerCell), "Level 2 is the maximum in the test data.");
        }

        [Test]
        public void PlaceOnlyMode_NeverRaisesTowers()
        {
            Create(deck: new[] { "c_gun" }, edit: data => data.Config["cards"]["cardMergeMode"] = "placeOnly");
            Session.Build.Place("gun", 1, TowerCell);
            Session.Cards.GrantPicks(1);
            Session.Cards.Choose(0);

            Assert.AreEqual(CardPlayResult.Invalid, Session.Cards.CheckPlay(TowerCell));
        }

        [Test]
        public void Reserve_HoldsOneCard_ForLater()
        {
            Create(deck: new[] { "c_gun" });
            Session.Cards.GrantPicks(2);
            Session.Cards.Choose(0);

            Assert.IsTrue(Session.Cards.StashPlacingCard());
            Assert.AreEqual(1, Session.Cards.Reserve.Count);

            Session.Cards.Choose(0); // Second pick opened automatically.
            Assert.IsFalse(Session.Cards.StashPlacingCard(), "The reserve has 1 slot.");
            Assert.IsFalse(Session.Cards.TakeFromReserve(0), "Not while another card waits.");

            Session.Cards.Play(TowerCell);
            Assert.IsTrue(Session.Cards.TakeFromReserve(0));
            Assert.AreEqual("c_gun", Session.Cards.PlacingCard.Id);
            Assert.AreEqual(0, Session.Cards.Reserve.Count);
        }

        [Test]
        public void StartingPicks_OpenWhenTheBattleStarts()
        {
            Create(edit: data => data.Config["experience"]["startingPicks"] = 2);

            Session.Start();

            Assert.IsTrue(Session.Cards.HasOffer);
            Assert.AreEqual(1, Session.Cards.PicksQueued);
        }

        [Test]
        public void LevelUp_OpensAnOffer()
        {
            Create();

            Session.Experience.Add(100);

            Assert.AreEqual(1, _offers.Count);
            Assert.IsTrue(Session.Cards.HasOffer);
        }

        [Test]
        public void DisposedSession_StopsListening()
        {
            Create();
            Session.Dispose();

            Bus.Publish(new LeveledUp { Level = 2 });

            Assert.IsFalse(Session.Cards.HasOffer);
        }
    }

    public sealed class MergeTests : SessionFixture
    {
        private static readonly GridCoord OtherCell = new GridCoord(3, 4);

        [SetUp]
        public void SetUp()
        {
            CreateSession();
        }

        [Test]
        public void TwoEqualTowers_BecomeOneOfTheNextLevel()
        {
            var merged = new List<TowersMerged>();
            var removed = new List<TowerRemoved>();
            var changed = new List<TowerLevelChanged>();
            Bus.Subscribe<TowersMerged>(merged.Add);
            Bus.Subscribe<TowerRemoved>(removed.Add);
            Bus.Subscribe<TowerLevelChanged>(changed.Add);
            var source = Session.Build.Place("gun", 1, OtherCell);
            var target = Session.Build.Place("gun", 1, TowerCell);

            Session.Merge.Merge(source, target);

            Assert.AreEqual(2, target.Level);
            Assert.AreEqual(10f, target.Stats.Damage, Tolerance);
            Assert.AreEqual(1, Session.Build.Towers.Count);
            Assert.AreEqual(PlacementResult.Ok, Session.Build.CanPlace(OtherCell), "The source cell is free again.");
            Assert.AreSame(source, removed[0].Tower);
            Assert.AreEqual(1, changed[0].OldLevel);
            Assert.AreEqual(OtherCell, merged[0].SourceCell);
        }

        [Test]
        public void DifferentLevels_ItselfOrMaxLevel_CannotMerge()
        {
            var a = Session.Build.Place("gun", 1, OtherCell);
            var b = Session.Build.Place("gun", 2, TowerCell);
            var c = Session.Build.Place("gun", 2, new GridCoord(4, 4));

            Assert.IsFalse(MergeService.CanMerge(a, b), "Different levels.");
            Assert.IsFalse(MergeService.CanMerge(a, a), "Same tower.");
            Assert.IsFalse(MergeService.CanMerge(b, c), "Level 2 is the maximum.");
            Assert.IsFalse(Session.Merge.HasPartner(a));
            Assert.Throws<System.InvalidOperationException>(() => Session.Merge.Merge(a, b));
        }

        [Test]
        public void HasPartner_FindsAnEqualTower()
        {
            var a = Session.Build.Place("gun", 1, OtherCell);
            Assert.IsFalse(Session.Merge.HasPartner(a));

            Session.Build.Place("gun", 1, TowerCell);

            Assert.IsTrue(Session.Merge.HasPartner(a));
        }
    }
}
