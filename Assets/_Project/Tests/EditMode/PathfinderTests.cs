using System.Collections.Generic;
using Game.Core.Grid;
using Game.Core.Pathfinding;
using NUnit.Framework;

namespace Game.Tests.Core
{
    public sealed class PathfinderTests
    {
        private readonly Pathfinder _pathfinder = new Pathfinder();
        private readonly List<GridCoord> _path = new List<GridCoord>();

        /// <summary>Builds a grid from rows written top (highest y) to bottom. '#' road, '.' empty, 'X' blocked.</summary>
        private static GridMap Parse(params string[] rows)
        {
            var height = rows.Length;
            var width = rows[0].Length;
            var map = new GridMap(width, height);
            for (var row = 0; row < height; row++)
            {
                var y = height - 1 - row;
                for (var x = 0; x < width; x++)
                {
                    switch (rows[row][x])
                    {
                        case '#':
                            map.Set(new GridCoord(x, y), CellType.Road);
                            break;
                        case 'X':
                            map.Set(new GridCoord(x, y), CellType.Blocked);
                            break;
                    }
                }
            }

            return map;
        }

        [Test]
        public void StraightRoad_ReturnsEveryCellInOrder()
        {
            var map = Parse("#####");

            Assert.IsTrue(_pathfinder.TryFindPath(map, new GridCoord(0, 0), new GridCoord(4, 0), _path));

            CollectionAssert.AreEqual(
                new[] { new GridCoord(0, 0), new GridCoord(1, 0), new GridCoord(2, 0), new GridCoord(3, 0), new GridCoord(4, 0) },
                _path);
        }

        [Test]
        public void FollowsTheOnlyRoadAroundAnObstacle()
        {
            var map = Parse(
                "#####",
                "#XXX#",
                "#...#");

            Assert.IsTrue(_pathfinder.TryFindPath(map, new GridCoord(0, 0), new GridCoord(4, 0), _path));

            Assert.AreEqual(9, _path.Count); // up 2, across 4, down 2, plus the start.
            Assert.AreEqual(new GridCoord(0, 0), _path[0]);
            Assert.AreEqual(new GridCoord(4, 0), _path[_path.Count - 1]);
        }

        [Test]
        public void PicksTheShortestOfTwoRoutes()
        {
            var map = Parse(
                "#######",
                "#.....#",
                "#.###.#",
                "###.###");

            Assert.IsTrue(_pathfinder.TryFindPath(map, new GridCoord(0, 0), new GridCoord(6, 0), _path));

            // Bottom route: 0,0 -> 2,0 -> 2,1 -> 4,1 -> 4,0 -> 6,0 = 9 cells. The top loop is longer.
            Assert.AreEqual(9, _path.Count);
        }

        [Test]
        public void ConsecutiveCellsAreOrthogonalNeighbours()
        {
            var map = Parse(
                "###..",
                "..#..",
                "..###");

            Assert.IsTrue(_pathfinder.TryFindPath(map, new GridCoord(0, 2), new GridCoord(4, 0), _path));
            for (var i = 1; i < _path.Count; i++)
            {
                Assert.AreEqual(1, GridCoord.ManhattanDistance(_path[i - 1], _path[i]), $"Step {i} is not adjacent.");
            }
        }

        [Test]
        public void DisconnectedRoad_ReturnsFalseAndEmptyPath()
        {
            var map = Parse("##.##");

            Assert.IsFalse(_pathfinder.TryFindPath(map, new GridCoord(0, 0), new GridCoord(4, 0), _path));
            Assert.IsEmpty(_path);
        }

        [Test]
        public void StartOrGoalNotWalkable_ReturnsFalse()
        {
            var map = Parse("#.#");

            Assert.IsFalse(_pathfinder.TryFindPath(map, new GridCoord(1, 0), new GridCoord(2, 0), _path));
            Assert.IsFalse(_pathfinder.TryFindPath(map, new GridCoord(0, 0), new GridCoord(9, 9), _path));
        }

        [Test]
        public void StartEqualsGoal_ReturnsSingleCell()
        {
            var map = Parse("#");

            Assert.IsTrue(_pathfinder.TryFindPath(map, new GridCoord(0, 0), new GridCoord(0, 0), _path));
            CollectionAssert.AreEqual(new[] { new GridCoord(0, 0) }, _path);
        }

        [Test]
        public void SpawnAndBaseCellsAreWalkable()
        {
            var map = Parse("###");
            map.Set(new GridCoord(0, 0), CellType.Spawn);
            map.Set(new GridCoord(2, 0), CellType.Base);

            Assert.IsTrue(_pathfinder.HasPath(map, new GridCoord(0, 0), new GridCoord(2, 0)));
        }

        [Test]
        public void SameQueryTwice_GivesTheSamePath()
        {
            var map = Parse(
                "#####",
                "#####",
                "#####");
            var first = new List<GridCoord>();
            var second = new List<GridCoord>();

            _pathfinder.TryFindPath(map, new GridCoord(0, 0), new GridCoord(4, 2), first);
            _pathfinder.TryFindPath(map, new GridCoord(0, 0), new GridCoord(4, 2), second);

            CollectionAssert.AreEqual(first, second);
            Assert.AreEqual(7, first.Count);
        }

        [Test]
        public void ReusingThePathfinderOnABiggerGrid_Works()
        {
            Assert.IsTrue(_pathfinder.HasPath(Parse("##"), new GridCoord(0, 0), new GridCoord(1, 0)));
            Assert.IsTrue(_pathfinder.HasPath(Parse("######"), new GridCoord(0, 0), new GridCoord(5, 0)));
        }
    }
}
