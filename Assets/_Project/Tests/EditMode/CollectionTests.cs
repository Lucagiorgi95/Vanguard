using System.Collections.Generic;
using System.Linq;
using Game.Core.Battle;
using Game.Core.Collection;
using Game.Core.Combat;
using Game.Core.Data;
using Game.Core.Mathematics;
using Game.Core.Randomness;
using Game.Core.Save;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Tests.Core
{
    public sealed class AbilityTests : SessionFixture
    {
        private static readonly Vec2 SpawnPoint = new Vec2(0f, 3f);

        [Test]
        public void AreaDamage_HitsEnemiesInRadius_AndStartsTheCooldown()
        {
            CreateSession(deck: new[] { "c_gun", "c_blast", "c_nova" });
            var near = Session.SpawnEnemy("grunt", "west");

            Assert.IsTrue(Session.UseAbility(0, SpawnPoint));
            Assert.AreEqual(6f, near.Hp, Tolerance);
            Assert.IsTrue(near.Statuses.IsActive(StatusEffectType.Slow));
            Assert.IsFalse(Session.Abilities.CanUse(0), "On cooldown.");
            Assert.IsFalse(Session.UseAbility(0, SpawnPoint));

            Session.Abilities.Tick(10f);
            Assert.IsTrue(Session.Abilities.CanUse(0));
            Assert.IsTrue(Session.UseAbility(0, new Vec2(5f, 0f)), "Far from the enemy: used, nobody hit.");
            Assert.AreEqual(6f, near.Hp, Tolerance);
        }

        [Test]
        public void Nova_WaitsForItsInitialCooldown_AndHitsOnlyItsLayer()
        {
            CreateSession(deck: new[] { "c_gun", "c_blast", "c_nova" });
            var grunt = Session.SpawnEnemy("grunt", "west");
            var bird = Session.SpawnEnemy("bird", "west");

            Assert.IsFalse(Session.UseAbility(1, default));
            Session.Abilities.Tick(5f);
            Assert.IsTrue(Session.UseAbility(1, default));
            Assert.AreEqual(10f, grunt.Hp, Tolerance);
            Assert.AreEqual(7f, bird.Hp, Tolerance);
        }

        [Test]
        public void TowerBoost_IsTemporary()
        {
            CreateSession(deck: new[] { "c_gun", "c_boost" });
            var tower = Session.Build.Place("gun", 1, TowerCell);

            Assert.IsTrue(Session.UseAbility(0, default));
            Assert.AreEqual(10f, tower.Stats.Damage, Tolerance);
            Session.Tick(3.1f);
            Assert.AreEqual(5f, tower.Stats.Damage, Tolerance);
        }

        [Test]
        public void Repair_RestoresBaseHp_UpToTheMaximum()
        {
            CreateSession(deck: new[] { "c_gun", "c_heal" });
            Session.Base.ApplyDamage(6);

            Assert.IsTrue(Session.UseAbility(0, default));
            Assert.AreEqual(8, Session.Base.Current);
            Session.Abilities.Tick(10f);
            Assert.IsTrue(Session.UseAbility(0, default));
            Assert.AreEqual(10, Session.Base.Current);
        }

        [Test]
        public void CardLevel_ScalesAbilityPower()
        {
            // Level 3, power 1 + 0.5 x 2 = 2: 8 damage instead of 4.
            CreateSession(deck: new[] { "c_gun", "c_blast" }, levels: new Dictionary<string, int> { { "c_blast", 3 } });
            var grunt = Session.SpawnEnemy("grunt", "west");

            Assert.IsTrue(Session.UseAbility(0, SpawnPoint));
            Assert.AreEqual(2f, grunt.Hp, Tolerance);
        }

        [Test]
        public void CardLevel_ScalesTowerDamageAndUpgrades()
        {
            CreateSession(deck: new[] { "c_gun", "c_dmg" }, levels: new Dictionary<string, int> { { "c_gun", 2 }, { "c_dmg", 3 } });
            var tower = Session.Build.Place("gun", 1, TowerCell);
            Assert.AreEqual(7.5f, tower.Stats.Damage, Tolerance, "Level 2: power 1.5.");

            Session.Upgrades.Apply(Data.Cards["c_dmg"], Session.Levels.PowerOf("c_dmg"));
            Assert.AreEqual(7.5f * 2f, tower.Stats.Damage, Tolerance, "+50% x power 2 = +100%.");
        }

        [Test]
        public void Abilities_CannotBeUsedWhileACardIsPending()
        {
            CreateSession(deck: new[] { "c_gun", "c_heal" });
            Session.Cards.GrantPicks(1);

            Assert.IsFalse(Session.UseAbility(0, default));
        }
    }

    public sealed class MegaTests : SessionFixture
    {
        private static readonly string[] Deck = { "c_gun", "c_dmg", "c_range", "c_crit", "c_mega" };

        [Test]
        public void Mega_IsNotOfferedBeforeItsLevel()
        {
            CreateSession(deck: new[] { "c_gun", "c_mega" });
            Session.Cards.GrantPicks(1);

            Assert.IsFalse(Session.Cards.CurrentOffer.Any(c => c.Type == CardType.Mega));
        }

        [Test]
        public void Mega_CanAppearFromItsMinLevel()
        {
            CreateSession(deck: new[] { "c_gun", "c_mega" });
            Session.Experience.Add(100); // Level 2.

            Assert.IsTrue(Session.Cards.CurrentOffer.Any(c => c.Type == CardType.Mega));
        }

        [Test]
        public void Mega_IsGuaranteedFromItsGuaranteedLevel([Range(1, 12)] int seed)
        {
            CreateSession(deck: Deck, seed: seed);
            Session.Experience.Add(100); // Level 2: maybe.
            var offer = Session.Cards.CurrentOffer;
            var gun = offer.ToList().FindIndex(c => c.Id == "c_gun");
            if (gun < 0)
            {
                Session.Cards.Choose(offer.ToList().FindIndex(c => c.Type == CardType.Upgrade));
            }
            else
            {
                Session.Cards.Choose(gun);
                Session.Cards.Play(TowerCell);
            }

            Assert.IsFalse(Session.Cards.MegaTaken);
            Session.Experience.Add(110); // Level 3: always.

            Assert.IsTrue(Session.Cards.CurrentOffer.Any(c => c.Type == CardType.Mega), $"seed {seed}");
        }

        [Test]
        public void Mega_PlacesItsTowerOnce_WithCardLevelPower()
        {
            CreateSession(deck: new[] { "c_gun", "c_mega" }, levels: new Dictionary<string, int> { { "c_mega", 3 } });
            Session.Experience.Add(210);
            var offer = Session.Cards.CurrentOffer.ToList();
            Session.Cards.Choose(offer.FindIndex(c => c.Type == CardType.Mega));

            Assert.IsTrue(Session.Cards.MegaTaken);
            Assert.AreEqual(Game.Core.Cards.CardPlayResult.Placed, Session.Cards.Play(TowerCell));
            Assert.IsTrue(Session.Build.TryGetTowerAt(TowerCell, out var mega));
            Assert.AreEqual("big", mega.Definition.Id);
            Assert.AreEqual(200f, mega.Stats.Damage, Tolerance);

            Session.Experience.Add(1000);
            Assert.IsFalse(Session.Cards.CurrentOffer.Any(c => c.Type == CardType.Mega), "Offered once per battle.");
        }
    }

    public sealed class DeckAndProfileTests
    {
        private GameData _data;

        [SetUp]
        public void SetUp()
        {
            var result = TestData.Valid().Load();
            Assert.IsTrue(result.Succeeded, result.Report.ToString());
            _data = result.Data;
        }

        [Test]
        public void DeckRules_ReportEveryProblem()
        {
            var problems = DeckRules.Validate(new List<string> { "c_dmg", "c_dmg", "ghost", "c_blast", "c_nova", "c_boost" }, _data);

            Assert.IsTrue(problems.Any(p => p.Code == DeckProblemCode.Duplicate && p.CardId == "c_dmg"));
            Assert.IsTrue(problems.Any(p => p.Code == DeckProblemCode.UnknownCard && p.CardId == "ghost"));
            Assert.IsTrue(problems.Any(p => p.Code == DeckProblemCode.TooMany && p.Type == CardType.Ability));
            Assert.IsTrue(problems.Any(p => p.Code == DeckProblemCode.NoStructure));
            Assert.IsEmpty(DeckRules.Validate(_data.Config.StarterDeck, _data));
        }

        [Test]
        public void CanAdd_RespectsSlotsAndDuplicates()
        {
            var deck = new List<string> { "c_gun", "c_blast", "c_nova" };

            Assert.IsFalse(DeckRules.CanAdd(deck, _data.Cards["c_gun"], _data), "Already in.");
            Assert.IsFalse(DeckRules.CanAdd(deck, _data.Cards["c_heal"], _data), "2 abilities max.");
            Assert.IsTrue(DeckRules.CanAdd(deck, _data.Cards["c_mega"], _data));
        }

        [Test]
        public void NewProfile_HasTheStarterDeckAndCoins()
        {
            var profile = PlayerProfile.CreateNew(_data, "Mazzo");

            Assert.AreEqual(100, profile.Coins);
            Assert.AreEqual(1, profile.Decks.Count);
            CollectionAssert.AreEqual(_data.Config.StarterDeck, profile.ActiveDeck.Cards);
            Assert.IsTrue(profile.IsPlayable(profile.ActiveDeck));
        }

        [Test]
        public void LevelUp_SpendsCoinsAndFragments_UpToTheMaximum()
        {
            var profile = PlayerProfile.CreateNew(_data, "Mazzo");
            var gun = _data.Cards["c_gun"];

            Assert.IsTrue(profile.LevelUp(gun));
            Assert.AreEqual(2, profile.LevelOf("c_gun"));
            Assert.AreEqual(90, profile.Coins);
            Assert.IsFalse(profile.CanLevelUp(gun), "Needs 5 fragments.");

            var rewards = new BattleRewards { Coins = 0 };
            rewards.Fragments["c_gun"] = 5;
            profile.ApplyRewards(rewards);
            Assert.IsTrue(profile.LevelUp(gun));
            Assert.AreEqual(3, profile.LevelOf("c_gun"));
            Assert.AreEqual(0, profile.FragmentsOf("c_gun"));
            Assert.IsNull(profile.NextLevelCost(gun), "Max level.");
            Assert.IsNull(profile.NextLevelCost(_data.Cards["c_detour"]), "Path cards have no levels.");
        }

        [Test]
        public void Decks_CanBeAddedUpToTheLimit_AndTheLastOneIsKept()
        {
            var profile = PlayerProfile.CreateNew(_data, "Mazzo");

            Assert.IsNotNull(profile.AddDeck("B"));
            Assert.IsNotNull(profile.AddDeck("C"));
            Assert.IsNull(profile.AddDeck("D"), "maxDecks = 3.");
            Assert.AreEqual(2, profile.ActiveDeckIndex);
            Assert.IsTrue(profile.DeleteDeck(2));
            Assert.IsTrue(profile.DeleteDeck(0));
            Assert.IsFalse(profile.DeleteDeck(0), "The last deck stays.");
            Assert.AreEqual("B", profile.ActiveDeck.Name);
        }

        [Test]
        public void Load_RepairsAnInconsistentSave()
        {
            var save = new SaveData
            {
                Coins = -5,
                ActiveDeck = 7,
                CardLevels = new Dictionary<string, int> { { "c_gun", 99 }, { "ghost", 2 } },
                Decks = new List<DeckData> { new DeckData { Name = "", Cards = new List<string> { "c_gun", "c_gun", "ghost" } } },
            };
            var profile = new PlayerProfile(save, _data, "Mazzo");

            Assert.AreEqual(0, profile.Coins);
            Assert.AreEqual(3, profile.LevelOf("c_gun"));
            Assert.IsFalse(profile.Data.CardLevels.ContainsKey("ghost"));
            CollectionAssert.AreEqual(new[] { "c_gun" }, profile.ActiveDeck.Cards);
            Assert.AreEqual("Mazzo", profile.ActiveDeck.Name);
            Assert.AreEqual(0, profile.ActiveDeckIndex);
        }

        [Test]
        public void Stars_FollowTheBaseHpLeft()
        {
            var config = _data.Config.Rewards;

            Assert.AreEqual(3, RewardCalculator.StarsFor(true, 10, 10, config));
            Assert.AreEqual(2, RewardCalculator.StarsFor(true, 6, 10, config));
            Assert.AreEqual(1, RewardCalculator.StarsFor(true, 1, 10, config));
            Assert.AreEqual(0, RewardCalculator.StarsFor(false, 10, 10, config));
        }

        [Test]
        public void Rewards_GiveCoinsAndFragments_AndKeepTheBestStars()
        {
            var deck = new[] { "c_gun", "c_dmg", "c_detour" }.Select(id => _data.Cards[id]).ToList();
            var victory = RewardCalculator.Compute(BattleOutcome.Victory, 10, 10, "m1", deck, _data.Config.Rewards, new SeededRandom(3));

            Assert.AreEqual(3, victory.Stars);
            Assert.AreEqual(25, victory.Coins);
            Assert.AreEqual(5, victory.Fragments.Values.Sum());
            Assert.AreEqual(2, victory.Fragments.Count);
            Assert.IsFalse(victory.Fragments.ContainsKey("c_detour"), "Path cards have no levels, so no fragments.");

            var defeat = RewardCalculator.Compute(BattleOutcome.Defeat, 0, 10, "m1", deck, _data.Config.Rewards, new SeededRandom(3));
            Assert.AreEqual(2, defeat.Coins);
            Assert.IsEmpty(defeat.Fragments);

            var profile = PlayerProfile.CreateNew(_data, "Mazzo");
            profile.ApplyRewards(victory);
            profile.ApplyRewards(defeat);
            Assert.AreEqual(3, profile.StarsOf("m1"));
            Assert.AreEqual(127, profile.Coins);
        }
    }

    public sealed class SaveTests
    {
        [Test]
        public void SaveData_RoundTrips()
        {
            var serializer = new SaveSerializer();
            var save = new SaveData { Coins = 42, ActiveDeck = 1 };
            save.CardLevels["c_gun"] = 3;
            save.Fragments["c_gun"] = 7;
            save.MapStars["m1"] = 2;
            save.Decks.Add(new DeckData { Name = "A", Cards = new List<string> { "c_gun" } });
            save.Decks.Add(new DeckData { Name = "B", Cards = new List<string> { "c_gun", "c_dmg" } });

            var json = serializer.Serialize(save);
            Assert.AreEqual(SaveLoadStatus.Ok, serializer.Deserialize(json, out var loaded, out var error), error);
            Assert.AreEqual(42, loaded.Coins);
            Assert.AreEqual(3, loaded.CardLevels["c_gun"]);
            Assert.AreEqual(7, loaded.Fragments["c_gun"]);
            Assert.AreEqual(2, loaded.MapStars["m1"]);
            Assert.AreEqual(1, loaded.ActiveDeck);
            CollectionAssert.AreEqual(new[] { "c_gun", "c_dmg" }, loaded.Decks[1].Cards);
            StringAssert.Contains("\"formatVersion\": 1", json);
        }

        [Test]
        public void BrokenOrNewerSaves_AreRecognised()
        {
            var serializer = new SaveSerializer();

            Assert.AreEqual(SaveLoadStatus.Corrupt, serializer.Deserialize("not json", out _, out _));
            Assert.AreEqual(SaveLoadStatus.Corrupt, serializer.Deserialize("{ \"coins\": 3 }", out _, out _));
            Assert.AreEqual(SaveLoadStatus.TooNew, serializer.Deserialize("{ \"formatVersion\": 99 }", out _, out _));
        }

        [Test]
        public void OldSaves_GoThroughTheMigrations()
        {
            // Pretend version 1 stored coins as "gold" and version 2 renamed it.
            var renameGold = new SaveMigration(1, json =>
            {
                json["coins"] = json["gold"];
                json.Remove("gold");
                return json;
            });
            var serializer = new SaveSerializer(new[] { renameGold }, 2);

            var status = serializer.Deserialize("{ \"formatVersion\": 1, \"gold\": 50 }", out var save, out var error);
            Assert.AreEqual(SaveLoadStatus.Migrated, status, error);
            Assert.AreEqual(50, save.Coins);
            Assert.AreEqual(2, save.FormatVersion);

            var tooFar = new SaveSerializer(new[] { renameGold }, 3);
            Assert.AreEqual(SaveLoadStatus.Corrupt, tooFar.Deserialize("{ \"formatVersion\": 1 }", out _, out _), "No migration 2 -> 3.");
        }
    }
}
