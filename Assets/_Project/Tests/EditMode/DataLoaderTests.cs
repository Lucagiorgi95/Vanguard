using System.Linq;
using Game.Core.Data;
using Game.Core.Grid;
using NUnit.Framework;
using Newtonsoft.Json.Linq;

namespace Game.Tests.Core
{
    public sealed class DataLoaderTests
    {
        private static void AssertHasError(DataLoadResult result, string file, string fragment)
        {
            Assert.IsFalse(result.Succeeded, "Expected the load to fail.");
            var match = result.Report.Errors.Any(e => e.StartsWith($"[{file}]") && e.Contains(fragment));
            Assert.IsTrue(match, $"No error in {file} containing '{fragment}'. Report: {result.Report}");
        }

        // ------------------------------------------------------------ loading

        [Test]
        public void ValidData_LoadsWithoutErrors()
        {
            var result = TestData.Valid().Load();

            Assert.IsTrue(result.Succeeded, result.Report.ToString());
            Assert.AreEqual(10, result.Data.Config.Base.MaxHp);
            Assert.AreEqual(2f, result.Data.Enemies["grunt"].Speed);
            Assert.AreEqual(new GridCoord(5, 3), result.Data.Maps["m1"].Base);
            Assert.AreSame(result.Data.Maps["m1"], result.Data.FirstMap);
        }

        [Test]
        public void MissingFile_IsReported()
        {
            var data = TestData.Valid();
            data.Missing.Add(DataFiles.Enemies);

            AssertHasError(data.Load(), DataFiles.Enemies, "not found");
        }

        [Test]
        public void MalformedJson_IsReported()
        {
            var data = TestData.Valid();
            data.RawOverrides[DataFiles.Config] = "{ \"formatVersion\": 1, ";

            AssertHasError(data.Load(), DataFiles.Config, "");
        }

        [Test]
        public void UnknownField_IsReportedAsTypo()
        {
            var data = TestData.Valid();
            data.Enemies["enemies"][0]["sped"] = 3;

            AssertHasError(data.Load(), DataFiles.Enemies, "sped");
        }

        [Test]
        public void MissingRequiredId_IsReported()
        {
            var data = TestData.Valid();
            ((JObject)data.Enemies["enemies"][0]).Remove("id");

            AssertHasError(data.Load(), DataFiles.Enemies, "'Id'");
        }

        [Test]
        public void WrongFormatVersion_IsReported()
        {
            var data = TestData.Valid();
            data.Cards["formatVersion"] = 99;

            AssertHasError(data.Load(), DataFiles.Cards, "formatVersion");
        }

        [Test]
        public void CellWithThreeNumbers_IsReported()
        {
            var data = TestData.Valid();
            data.Map["base"] = new JArray(1, 2, 3);

            AssertHasError(data.Load(), DataFiles.Chapters, "[x, y]");
        }

        // ------------------------------------------------------------ validation

        [Test]
        public void DuplicateEnemyId_IsReported()
        {
            var data = TestData.Valid();
            ((JArray)data.Enemies["enemies"]).Add(data.Enemies["enemies"][0].DeepClone());

            AssertHasError(data.Load(), DataFiles.Enemies, "duplicate enemy id 'grunt'");
        }

        [Test]
        public void BrokenReferenceFromConfig_IsReported()
        {
            var data = TestData.Valid();
            data.Config["debug"]["testTowerId"] = "ghost";

            AssertHasError(data.Load(), DataFiles.Config, "'ghost'");
        }

        [Test]
        public void MissingStringKey_IsReported()
        {
            var data = TestData.Valid();
            data.Enemies["enemies"][0]["nameKey"] = "enemy.unknown";

            AssertHasError(data.Load(), DataFiles.Enemies, "enemy.unknown");
        }

        [TestCase("speed", "500")]
        [TestCase("speed", "0")]
        [TestCase("maxHp", "-5")]
        [TestCase("baseDamage", "-1")]
        [TestCase("exp", "-3")]
        public void EnemyValueOutOfRange_IsReported(string field, string jsonValue)
        {
            var data = TestData.Valid();
            data.Enemies["enemies"][0][field] = JToken.Parse(jsonValue);

            AssertHasError(data.Load(), DataFiles.Enemies, $"enemy 'grunt'.{field}");
        }

        [Test]
        public void DecimalInIntegerField_IsReported()
        {
            var data = TestData.Valid();
            data.Enemies["enemies"][0]["baseDamage"] = 1.5;

            AssertHasError(data.Load(), DataFiles.Enemies, "baseDamage");
        }

        [Test]
        public void CameraZoomRangeInverted_IsReported()
        {
            var data = TestData.Valid();
            data.Config["camera"]["zoomMax"] = 1;

            AssertHasError(data.Load(), DataFiles.Config, "zoomMax");
        }

        [Test]
        public void SpawnNotOnEdge_IsReported()
        {
            var data = TestData.Valid();
            data.Map["spawns"][0]["cell"] = new JArray(1, 3);
            data.Map["roads"][0][0] = new JArray(1, 3);

            AssertHasError(data.Load(), DataFiles.Chapters, "must be on the map edge");
        }

        [Test]
        public void BaseOutsideGrid_IsReported()
        {
            var data = TestData.Valid();
            data.Map["base"] = new JArray(9, 3);

            AssertHasError(data.Load(), DataFiles.Chapters, "outside");
        }

        [Test]
        public void DiagonalRoad_IsReported()
        {
            var data = TestData.Valid();
            data.Map["roads"][0] = JArray.Parse("[[0, 3], [5, 5]]");

            AssertHasError(data.Load(), DataFiles.Chapters, "diagonal");
        }

        [Test]
        public void RoadThatDoesNotReachTheBase_IsReported()
        {
            var data = TestData.Valid();
            data.Map["roads"][0] = JArray.Parse("[[0, 3], [3, 3]]");

            AssertHasError(data.Load(), DataFiles.Chapters, "no road from spawn 'west'");
        }

        [Test]
        public void ObstacleOnRoad_IsReported()
        {
            var data = TestData.Valid();
            ((JArray)data.Map["blocked"]).Add(new JArray(2, 3));

            AssertHasError(data.Load(), DataFiles.Chapters, "lies on a road");
        }

        [Test]
        public void GridTooSmall_IsReported()
        {
            var data = TestData.Valid();
            data.Map["width"] = 2;

            AssertHasError(data.Load(), DataFiles.Chapters, "width");
        }

        [Test]
        public void DuplicateMapIdAcrossChapters_IsReported()
        {
            var data = TestData.Valid();
            var second = (JObject)data.Chapters["chapters"][0].DeepClone();
            second["id"] = "c2";
            ((JArray)data.Chapters["chapters"]).Add(second);

            AssertHasError(data.Load(), DataFiles.Chapters, "duplicate map id 'm1'");
        }

        // ------------------------------------------------------------ towers and waves (M2)

        [Test]
        public void ValidData_LoadsTowersAndWaves()
        {
            var data = TestData.Valid().Load().Data;

            var gun = data.Towers["gun"];
            Assert.AreEqual(2, gun.Levels.Count);
            Assert.AreEqual(Game.Core.Combat.TargetLayer.Ground, gun.Targets, "Default layer.");
            Assert.AreEqual(1f, gun.Levels[0].CritMultiplier, "Default crit multiplier.");
            Assert.AreEqual(2, data.WaveSets["w1"].Waves.Count);
            Assert.AreEqual(0.5f, data.WaveSets["w1"].Waves[1].Groups[0].Delay);
        }

        [Test]
        public void TowerLevelCount_MustMatchMaxLevel()
        {
            var data = TestData.Valid();
            ((JArray)data.Towers["towers"][0]["levels"]).RemoveAt(1);

            AssertHasError(data.Load(), DataFiles.Towers, "defines 1 levels");
        }

        [Test]
        public void TowerValueOutOfRange_IsReported()
        {
            var data = TestData.Valid();
            data.Towers["towers"][0]["levels"][1]["fireInterval"] = 0;

            AssertHasError(data.Load(), DataFiles.Towers, "level 2.fireInterval");
        }

        [Test]
        public void TowerEffectOutOfRange_IsReported()
        {
            var data = TestData.Valid();
            data.Towers["towers"][0]["levels"][0]["effects"] = JArray.Parse("[ { 'type': 'slow', 'magnitude': 1.5, 'duration': 1 } ]");

            AssertHasError(data.Load(), DataFiles.Towers, "magnitude");
        }

        [Test]
        public void MissingTowerDescription_IsReported()
        {
            var data = TestData.Valid();
            data.Towers["towers"][0]["descriptionKey"] = "tower.nothing";

            AssertHasError(data.Load(), DataFiles.Towers, "tower.nothing");
        }

        [Test]
        public void WaveWithUnknownEnemy_IsReported()
        {
            var data = TestData.Valid();
            data.Waves["waveSets"][0]["waves"][0]["groups"][0]["enemy"] = "ghost";

            AssertHasError(data.Load(), DataFiles.Waves, "enemy 'ghost'");
        }

        [Test]
        public void WaveWithoutGroups_IsReported()
        {
            var data = TestData.Valid();
            data.Waves["waveSets"][0]["waves"][1]["groups"] = new JArray();

            AssertHasError(data.Load(), DataFiles.Waves, "wave 2 has no groups");
        }

        [Test]
        public void MapWithUnknownWaveSet_IsReported()
        {
            var data = TestData.Valid();
            data.Map["waveSet"] = "nope";

            AssertHasError(data.Load(), DataFiles.Chapters, "wave set 'nope'");
        }

        [Test]
        public void WaveGroupOnUnknownSpawn_IsReported()
        {
            var data = TestData.Valid();
            data.Waves["waveSets"][0]["waves"][0]["groups"][0]["spawn"] = "north";

            AssertHasError(data.Load(), DataFiles.Chapters, "spawn 'north'");
        }

        [Test]
        public void EnemyArmourOutOfRange_IsReported()
        {
            var data = TestData.Valid();
            data.Enemies["enemies"][1]["armor"] = 1;

            AssertHasError(data.Load(), DataFiles.Enemies, "armor");
        }

        // ------------------------------------------------------------ cards and deck (M3)

        [Test]
        public void StructureCardWithUnknownTower_IsReported()
        {
            var data = TestData.Valid();
            data.Cards["cards"][0]["tower"] = "ghost";

            AssertHasError(data.Load(), DataFiles.Cards, "tower 'ghost'");
        }

        [Test]
        public void UpgradeCardWithoutUpgrade_IsReported()
        {
            var data = TestData.Valid();
            ((JObject)data.Cards["cards"][1]).Remove("upgrade");

            AssertHasError(data.Load(), DataFiles.Cards, "needs an 'upgrade' block");
        }

        [Test]
        public void UpgradeValueOutOfRange_IsReported()
        {
            var data = TestData.Valid();
            data.Cards["cards"][3]["upgrade"]["value"] = 2; // Crit chance above 1.

            AssertHasError(data.Load(), DataFiles.Cards, "upgrade.value");
        }

        [Test]
        public void PathCardWithoutPathBlock_IsReported()
        {
            var data = TestData.Valid();
            data.Cards["cards"][1]["type"] = "path";

            AssertHasError(data.Load(), DataFiles.Cards, "needs a 'path' block");
        }

        [Test]
        public void PathShapeProblems_AreReported()
        {
            var data = TestData.Valid();
            data.Cards["cards"][5]["path"]["span"] = 2; // c_detour: even span.
            data.Cards["cards"][6]["path"]["depth"] = 1; // c_junction: branches would touch.

            var result = data.Load();
            AssertHasError(result, DataFiles.Cards, "path.span must be odd");
            AssertHasError(result, DataFiles.Cards, "'c_junction'.path.depth");
        }

        [Test]
        public void AbilityAndMegaProblems_AreReported()
        {
            var data = TestData.Valid();
            ((JObject)data.Cards["cards"][9]).Remove("ability"); // c_blast
            data.Cards["cards"][8]["tower"] = "gun"; // c_mega on a normal tower
            data.Cards["cards"][0]["tower"] = "big"; // c_gun on the Mega tower

            var result = data.Load();
            AssertHasError(result, DataFiles.Cards, "needs an 'ability' block");
            AssertHasError(result, DataFiles.Cards, "is not a Mega tower");
            AssertHasError(result, DataFiles.Cards, "use a Mega card");
        }

        [Test]
        public void ProgressionConfigProblems_AreReported()
        {
            var data = TestData.Valid();
            ((JArray)data.Config["collection"]["levelCosts"]).RemoveAt(0);
            data.Config["rewards"]["starHpThresholds"] = JArray.Parse("[ 0.5, 0.2, 1 ]");

            var result = data.Load();
            AssertHasError(result, DataFiles.Config, "collection.levelCosts has 1 entries");
            AssertHasError(result, DataFiles.Config, "ascending order");
        }

        [Test]
        public void StarterDeckProblems_AreReported()
        {
            var data = TestData.Valid();
            data.Config["starterDeck"] = JArray.Parse("[ 'c_dmg', 'c_dmg', 'ghost' ]");

            var result = data.Load();

            AssertHasError(result, DataFiles.Config, "twice");
            AssertHasError(result, DataFiles.Config, "'ghost'");
            AssertHasError(result, DataFiles.Config, "no Structure card");
        }

        [Test]
        public void ZeroExpLevel_IsReported()
        {
            var data = TestData.Valid();
            data.Config["experience"]["firstLevelExp"] = 0;

            AssertHasError(data.Load(), DataFiles.Config, "experience.firstLevelExp");
        }

        [Test]
        public void EmptyGameSpeeds_AreReported()
        {
            var data = TestData.Valid();
            data.Config["gameSpeed"]["steps"] = new JArray();

            AssertHasError(data.Load(), DataFiles.Config, "gameSpeed.steps");
        }
    }
}
