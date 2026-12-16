using System.Collections.Generic;
using Game.Core.Grid;
using NUnit.Framework;

namespace Game.Tests.Core
{
    public sealed class MapBuilderTests
    {
        private readonly List<GridCoord> _cells = new List<GridCoord>();

        [Test]
        public void Polyline_WithCorner_ExpandsWithoutDuplicates()
        {
            var waypoints = new[] { new GridCoord(0, 0), new GridCoord(0, 2), new GridCoord(2, 2) };

            Assert.IsTrue(MapBuilder.TryExpandPolyline(waypoints, _cells, out _));

            CollectionAssert.AreEqual(
                new[] { new GridCoord(0, 0), new GridCoord(0, 1), new GridCoord(0, 2), new GridCoord(1, 2), new GridCoord(2, 2) },
                _cells);
        }

        [Test]
        public void Polyline_GoingBackwards_Works()
        {
            var waypoints = new[] { new GridCoord(3, 1), new GridCoord(1, 1) };

            Assert.IsTrue(MapBuilder.TryExpandPolyline(waypoints, _cells, out _));

            CollectionAssert.AreEqual(new[] { new GridCoord(3, 1), new GridCoord(2, 1), new GridCoord(1, 1) }, _cells);
        }

        [Test]
        public void Polyline_Diagonal_IsRejected()
        {
            var waypoints = new[] { new GridCoord(0, 0), new GridCoord(2, 2) };

            Assert.IsFalse(MapBuilder.TryExpandPolyline(waypoints, _cells, out var error));
            StringAssert.Contains("diagonal", error);
        }

        [Test]
        public void Polyline_TooShortOrRepeated_IsRejected()
        {
            Assert.IsFalse(MapBuilder.TryExpandPolyline(new[] { new GridCoord(0, 0) }, _cells, out _));
            Assert.IsFalse(MapBuilder.TryExpandPolyline(new[] { new GridCoord(0, 0), new GridCoord(0, 0) }, _cells, out _));
        }

        [Test]
        public void Build_PaintsRoadsObstaclesSpawnAndBase()
        {
            var data = TestData.Valid().Load();
            Assert.IsTrue(data.Succeeded, data.Report.ToString());

            var map = MapBuilder.Build(data.Data.Maps["m1"]);

            Assert.AreEqual(6, map.Width);
            Assert.AreEqual(6, map.Height);
            Assert.AreEqual(CellType.Spawn, map.Get(new GridCoord(0, 3)));
            Assert.AreEqual(CellType.Road, map.Get(new GridCoord(2, 3)));
            Assert.AreEqual(CellType.Base, map.Get(new GridCoord(5, 3)));
            Assert.AreEqual(CellType.Blocked, map.Get(new GridCoord(2, 1)));
            Assert.AreEqual(CellType.Empty, map.Get(new GridCoord(0, 0)));
        }

        [Test]
        public void GridMap_EdgeAndBounds()
        {
            var map = new GridMap(4, 3);

            Assert.IsTrue(map.IsOnEdge(new GridCoord(0, 1)));
            Assert.IsTrue(map.IsOnEdge(new GridCoord(3, 2)));
            Assert.IsFalse(map.IsOnEdge(new GridCoord(1, 1)));
            Assert.IsFalse(map.InBounds(new GridCoord(4, 0)));
            Assert.IsFalse(map.InBounds(new GridCoord(0, -1)));
        }
    }
}
