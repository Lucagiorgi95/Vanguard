using System.Collections.Generic;
using System.Linq;
using Game.Core.Battle;
using Game.Core.Cards;
using Game.Core.Data;
using Game.Core.Grid;
using Game.Core.Mathematics;
using Game.Core.Paths;
using Game.Core.Pathfinding;
using Game.Core.Towers;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Tests.Core
{
    public sealed class PathfinderCrossingTests
    {
        // 5x5: a horizontal road (y = 2) and a vertical road (x = 2) meeting in the centre.
        private static GridMap Cross(CellType centre)
        {
            var map = new GridMap(5, 5);
            for (var i = 0; i < 5; i++)
            {
                map.Set(new GridCoord(i, 2), CellType.Road);
                map.Set(new GridCoord(2, i), CellType.Road);
            }

            map.Set(new GridCoord(2, 2), centre);
            return map;
        }

        [Test]
        public void Crossing_LetsWalkersGoStraightButNotTurn()
        {
            var finder = new Pathfinder();
            var path = new List<GridCoord>();
            var crossing = Cross(CellType.Crossing);

            Assert.IsTrue(finder.TryFindPath(crossing, new GridCoord(0, 2), new GridCoord(4, 2), path));
            Assert.IsTrue(finder.TryFindPath(crossing, new GridCoord(2, 0), new GridCoord(2, 4), path));
            Assert.IsFalse(finder.TryFindPath(crossing, new GridCoord(0, 2), new GridCoord(2, 4), path), "Turned on a crossing.");
            Assert.IsTrue(finder.TryFindPath(Cross(CellType.Road), new GridCoord(0, 2), new GridCoord(2, 4), path));
        }

        [Test]
        public void StartHeading_OnACrossing_IsKept()
        {
            var finder = new Pathfinder();
            var path = new List<GridCoord>();
            var crossing = Cross(CellType.Crossing);
            var centre = new GridCoord(2, 2);

            Assert.IsFalse(finder.TryFindPath(crossing, centre, new GridCoord(2, 4), path, 1, null), "Heading east, cannot go north.");
            Assert.IsTrue(finder.TryFindPath(crossing, centre, new GridCoord(2, 4), path, 0, null));
        }

        [Test]
        public void BlockedMask_IsAvoided()
        {
            var finder = new Pathfinder();
            var path = new List<GridCoord>();
            var map = Cross(CellType.Road);
            var blocked = new bool[map.CellCount];
            blocked[map.ToIndex(new GridCoord(1, 2))] = true;

            Assert.IsFalse(finder.TryFindPath(map, new GridCoord(0, 2), new GridCoord(4, 2), path, GridCoord.NoDirection, blocked));
        }
    }

    public sealed class PathCardTests : SessionFixture
    {
        private static readonly string[] PathDeck = { "c_detour", "c_junction", "c_bridge" };
        private static readonly GridCoord Middle = new GridCoord(4, 4);
        private const int North = 0;
        private const int South = 2;

        /// <summary>9x9, spawn west [0,4], base east [8,4], straight road along y = 4 (length 8).</summary>
        private void CreateWide(string extraRoads = "", string blocked = "[]", string[] deck = null)
        {
            CreateSession(d =>
            {
                var map = d.Map;
                map["width"] = 9;
                map["height"] = 9;
                map["spawns"] = JArray.Parse("[ { 'id': 'west', 'cell': [0, 4] } ]");
                map["base"] = JArray.Parse("[8, 4]");
                map["roads"] = JArray.Parse("[ [ [0, 4], [8, 4] ]" + extraRoads + " ]");
                map["blocked"] = JArray.Parse(blocked);
            }, deck ?? PathDeck);
        }

        private CardDefinition Card(string id)
        {
            return Data.Cards[id];
        }

        private float RouteLength()
        {
            Assert.IsTrue(Session.Routes.TryGetRoute("west", out var route));
            return route.TotalLength;
        }

        [Test]
        public void Detour_ReplacesTheStretchWithALongerLoop()
        {
            CreateWide();
            var plan = Session.Paths.Plan(Card("c_detour"), Middle, North);

            Assert.IsTrue(plan.IsValid, plan.Error.ToString());
            Assert.AreEqual(7, plan.Loop.Count);
            Assert.AreEqual(3, plan.Removed.Count);
            Assert.AreEqual(4, plan.LengthGain);
            Assert.IsTrue(Session.Paths.Apply(plan));
            Assert.AreEqual(CellType.Empty, Session.Grid.Get(Middle));
            Assert.AreEqual(CellType.Road, Session.Grid.Get(new GridCoord(4, 6)));
            Assert.AreEqual(12f, RouteLength(), Tolerance);
            Assert.AreEqual(PlacementResult.Ok, Session.Build.CanPlace(Middle), "The removed stretch becomes buildable.");
            Assert.AreEqual(1, Session.Paths.PlaysOf(Card("c_detour")));
        }

        [Test]
        public void Resolve_PutsTheLoopOnThePointerSide()
        {
            CreateWide();
            var card = Card("c_detour");

            Assert.AreEqual(South, Session.Paths.Resolve(card, Middle, new Vec2(4f, 3.7f)).Side);
            Assert.AreEqual(North, Session.Paths.Resolve(card, Middle, new Vec2(4f, 4.3f)).Side);

            // Over free ground: the nearest straight road, bulging towards the pointer.
            var fromGround = Session.Paths.Resolve(card, new GridCoord(4, 6), new Vec2(4f, 6f));
            Assert.AreEqual(Middle, fromGround.Anchor);
            Assert.AreEqual(North, fromGround.Side);
            Assert.IsTrue(fromGround.IsValid);

            Assert.AreEqual(PathPlacementError.NotOnRoad, Session.Paths.Resolve(card, new GridCoord(4, 0), new Vec2(4f, 0f)).Error);
        }

        [Test]
        public void StretchMustBeStraightAndInside()
        {
            CreateWide();

            // The stretch around [1,4] would start outside the map.
            Assert.AreEqual(PathPlacementError.NotStraight, Session.Paths.Plan(Card("c_detour"), new GridCoord(1, 4), North).Error);

            // A loop to the east needs a north-south stretch: the road here runs east-west.
            Assert.AreEqual(PathPlacementError.NotStraight, Session.Paths.Plan(Card("c_detour"), Middle, 1).Error);
        }

        [Test]
        public void ObstaclesAndTowers_StopADetour_ButABridgePassesOverObstacles()
        {
            CreateWide(blocked: "[ [4, 6], [4, 7] ]");
            Assert.AreEqual(PathPlacementError.CellNotFree, Session.Paths.Plan(Card("c_detour"), Middle, North).Error);

            var bridge = Session.Paths.Plan(Card("c_bridge"), Middle, North);
            Assert.IsTrue(bridge.IsValid, bridge.Error.ToString());
            Assert.IsTrue(Session.Paths.Apply(bridge));
            Assert.AreEqual(CellType.Bridge, Session.Grid.Get(new GridCoord(4, 7)));
            Assert.IsTrue(Session.Paths.TryGetBridgeAxis(new GridCoord(4, 7), out var horizontal));
            Assert.IsTrue(horizontal, "The deck runs along the loop (east-west here).");
            Assert.AreEqual(14f, RouteLength(), Tolerance);

            CreateWide();
            Session.Build.Place("gun", 1, new GridCoord(3, 6));
            Assert.AreEqual(PathPlacementError.CellNotFree, Session.Paths.Plan(Card("c_detour"), Middle, North).Error);
        }

        [Test]
        public void Loop_CannotTouchAnotherRoad()
        {
            // A dead-end road going south from [6,4]: the loop on the south side would run next to it.
            CreateWide(", [ [6, 4], [6, 1] ]");
            Assert.AreEqual(PathPlacementError.TouchesRoad, Session.Paths.Plan(Card("c_detour"), new GridCoord(3, 4), South).Error);
        }

        [Test]
        public void Bridge_CrossesAnotherRoadStraightOn()
        {
            // A separate stretch of road at x = 4, y = 6..8: the bridge loop (3 cells north) passes over [4,7].
            CreateWide(", [ [4, 6], [4, 8] ]");
            var plan = Session.Paths.Plan(Card("c_bridge"), Middle, North);

            Assert.IsTrue(plan.IsValid, plan.Error.ToString());
            Assert.IsTrue(Session.Paths.Apply(plan));
            Assert.AreEqual(CellType.Crossing, Session.Grid.Get(new GridCoord(4, 7)));
            Assert.AreEqual(14f, RouteLength(), Tolerance);
        }

        [Test]
        public void Junction_KeepsTheStretch_AndEnemiesAlternate()
        {
            CreateWide();
            var plan = Session.Paths.Plan(Card("c_junction"), Middle, North);
            Assert.IsTrue(Session.Paths.Apply(plan));

            Assert.AreEqual(CellType.Road, Session.Grid.Get(Middle));
            Assert.AreEqual(2, Session.Routes.VariantCount);
            var first = Session.SpawnEnemy("grunt", "west");
            var second = Session.SpawnEnemy("grunt", "west");
            var third = Session.SpawnEnemy("grunt", "west");
            Assert.AreEqual(8f, first.Route.TotalLength, Tolerance);
            Assert.AreEqual(12f, second.Route.TotalLength, Tolerance);
            Assert.AreEqual(8f, third.Route.TotalLength, Tolerance);

            Assert.AreEqual(PathPlacementError.CutsJunction, Session.Paths.Plan(Card("c_detour"), Middle, South).Error);
        }

        [Test]
        public void TwoJunctions_GiveFourVariants_AndRespectMaxStacks()
        {
            CreateWide();
            var junction = Card("c_junction");
            Assert.IsTrue(Session.Paths.Apply(Session.Paths.Plan(junction, new GridCoord(2, 4), North)));
            var second = Session.Paths.Plan(junction, new GridCoord(6, 4), South);
            Assert.IsTrue(second.IsValid, second.Error.ToString());
            Assert.IsTrue(Session.Paths.Apply(second));

            Assert.AreEqual(4, Session.Routes.VariantCount);
            var lengths = Enumerable.Range(0, 4).Select(_ => Session.SpawnEnemy("grunt", "west").Route.TotalLength).OrderBy(l => l).ToArray();
            CollectionAssert.AreEqual(new[] { 8f, 12f, 12f, 16f }, lengths);

            Assert.IsFalse(Session.Paths.CanTake(junction), "maxStacks = 2.");
            Assert.IsFalse(Session.Paths.HasAnyPlacement(junction));
        }

        [Test]
        public void EnemiesOnTheRemovedStretch_AreReroutedFromWhereTheyStand()
        {
            CreateWide();
            var walker = Session.SpawnEnemy("grunt", "west");
            Run(1.75f); // Speed 2: 3.5 cells, between [3,4] and [4,4].
            var before = walker.Position;

            Assert.IsTrue(Session.Paths.Apply(Session.Paths.Plan(Card("c_detour"), Middle, North)));

            Assert.AreEqual(before.X, walker.Position.X, Tolerance);
            Assert.AreEqual(before.Y, walker.Position.Y, Tolerance);
            var cells = walker.Route.Cells;
            Assert.AreEqual(new GridCoord(8, 4), cells[cells.Count - 1]);
            Assert.AreEqual(new GridCoord(2, 4), cells[0], "Back to the nearest road cell, then round the loop.");

            Run(walker.Route.TotalLength / 2f + 0.5f);
            Assert.IsFalse(walker.IsAlive, "It reached the base.");
            Assert.Less(Session.Base.Current, Session.Base.Max);
        }

        [Test]
        public void FlyingEnemies_IgnoreRoads()
        {
            CreateWide();
            var bird = Session.SpawnEnemy("bird", "west");
            var route = bird.Route;

            Assert.IsTrue(Session.Paths.Apply(Session.Paths.Plan(Card("c_detour"), Middle, North)));

            Assert.AreSame(route, bird.Route, "Flyers are not rerouted.");
            Assert.AreEqual(8f, bird.Route.TotalLength, Tolerance);
            Assert.AreEqual(12f, Session.SpawnEnemy("grunt", "west").Route.TotalLength, Tolerance);
            Assert.AreEqual(8f, Session.SpawnEnemy("bird", "west").Route.TotalLength, Tolerance);
        }

        [Test]
        public void PathCard_IsChosenPreviewedAndPlayed()
        {
            CreateWide(deck: new[] { "c_detour" });
            CardDefinition played = null;
            Bus.Subscribe<CardPlayed>(e => played = e.Card);
            Session.Cards.GrantPicks(1);
            Session.Cards.Choose(0);

            Assert.AreEqual("c_detour", Session.Cards.PlacingCard.Id);
            Assert.IsTrue(Session.IsWaitingForPlayer);
            Assert.AreEqual(CardPlayResult.Invalid, Session.Cards.CheckPlay(new GridCoord(4, 6)), "Path cards are not played on a cell.");

            var plan = Session.Cards.PreviewPath(Middle, new Vec2(4f, 4.3f));
            Assert.IsTrue(plan.IsValid);
            Assert.IsTrue(Session.Cards.PlayPath(plan));
            Assert.IsNull(Session.Cards.PlacingCard);
            Assert.AreEqual("c_detour", played.Id);
            Assert.AreEqual(12f, RouteLength(), Tolerance);
        }

        [Test]
        public void PathCard_CanGoToTheReserve()
        {
            CreateWide(deck: new[] { "c_detour" });
            Session.Cards.GrantPicks(1);
            Session.Cards.Choose(0);

            Assert.IsTrue(Session.Cards.StashPlacingCard());
            Assert.AreEqual("c_detour", Session.Cards.Reserve[0].Id);
        }

        [Test]
        public void PathCard_WithNoPlacement_IsNotOffered()
        {
            // 6x4 map, road on y = 1: south the loop leaves the map, north it hits the rocks on y = 3.
            CreateSession(d =>
            {
                var map = d.Map;
                map["height"] = 4;
                map["spawns"] = JArray.Parse("[ { 'id': 'west', 'cell': [0, 1] } ]");
                map["base"] = JArray.Parse("[5, 1]");
                map["roads"] = JArray.Parse("[ [ [0, 1], [5, 1] ] ]");
                map["blocked"] = JArray.Parse("[ [0, 3], [1, 3], [2, 3], [3, 3], [4, 3], [5, 3] ]");
            }, new[] { "c_detour", "c_dmg" });

            Session.Cards.GrantPicks(1);

            Assert.AreEqual(1, Session.Cards.CurrentOffer.Count);
            Assert.AreEqual("c_dmg", Session.Cards.CurrentOffer[0].Id);
        }
    }
}
