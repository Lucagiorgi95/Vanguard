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
            data.Config["debug"]["testEnemyId"] = "ghost";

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
    }
}
