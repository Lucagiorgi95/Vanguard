using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Mathematics;
using Game.Core.Pathfinding;
using Game.Core.Towers;

namespace Game.Core.Paths
{
    /// <summary>Why a Path card cannot go where the pointer is.</summary>
    public enum PathPlacementError
    {
        None = 0,

        /// <summary>No straight road under or near the pointer.</summary>
        NotOnRoad = 1,

        /// <summary>The stretch is not straight (corner, branch, crossing, spawn or base inside it).</summary>
        NotStraight = 2,

        /// <summary>The loop would leave the map.</summary>
        OutOfBounds = 3,

        /// <summary>A loop cell is taken (tower, obstacle, road) and this card cannot pass over it.</summary>
        CellNotFree = 4,

        /// <summary>The loop would touch another road and create a shortcut.</summary>
        TouchesRoad = 5,

        /// <summary>The stretch belongs to a T junction.</summary>
        CutsJunction = 6,

        /// <summary>Some spawn could no longer reach the base.</summary>
        CutsRoute = 7,
    }

    /// <summary>The roads changed (Path card played). Cells lists every cell whose type changed.</summary>
    public struct RoadsChanged : IGameEvent
    {
        public IReadOnlyList<GridCoord> Cells;
        public CardDefinition Card;
    }

    /// <summary>
    /// Where and how a Path card would change the road, with the verdict. Built by <see cref="PathService"/>;
    /// the views draw <see cref="Loop"/> and <see cref="Removed"/> as a preview even when it is not valid.
    /// </summary>
    public sealed class PathPlan
    {
        internal PathPlan(CardDefinition card, GridCoord anchor, int side)
        {
            Card = card;
            Anchor = anchor;
            Side = side;
        }

        public CardDefinition Card { get; }

        /// <summary>Middle cell of the straight stretch.</summary>
        public GridCoord Anchor { get; }

        /// <summary>Direction (N, E, S, W) the loop bulges towards, or <see cref="GridCoord.NoDirection"/>.</summary>
        public int Side { get; }

        /// <summary>New road cells in walking order (from the stretch start to its end).</summary>
        public List<GridCoord> Loop { get; } = new List<GridCoord>();

        /// <summary>Cell type each loop cell will get (Road, Bridge over an obstacle, Crossing over a road).</summary>
        public List<CellType> LoopTypes { get; } = new List<CellType>();

        /// <summary>The straight stretch the card works on.</summary>
        public List<GridCoord> Stretch { get; } = new List<GridCoord>();

        /// <summary>Road cells that become free ground (detour and bridge; a junction keeps the stretch).</summary>
        public List<GridCoord> Removed { get; } = new List<GridCoord>();

        public PathPlacementError Error { get; internal set; }

        public bool IsValid => Error == PathPlacementError.None;

        /// <summary>Road cells gained (loop) minus road cells lost.</summary>
        public int LengthGain => Loop.Count - Removed.Count;
    }

    /// <summary>
    /// Path cards (D11): one road that the player reshapes.
    /// The card picks a straight stretch of <c>span</c> road cells and builds a loop <c>depth</c> cells beside it:
    /// out from the cell before the stretch, along it, and back into the cell after it.
    /// A detour removes the stretch (the road gets longer, the stretch becomes buildable ground); a junction keeps it
    /// (enemies alternate between the two branches); a bridge is a detour that may pass over obstacles and roads.
    /// A loop must not touch other roads, so no shortcut can appear; every spawn must still reach the base.
    /// Enemies already on the road get a new route from where they stand.
    /// </summary>
    public sealed class PathService
    {
        private readonly GridMap _grid;
        private readonly RouteService _routes;
        private readonly BuildService _build;
        private readonly EnemyService _enemies;
        private readonly IEventBus _bus;
        private readonly Pathfinder _pathfinder = new Pathfinder();
        private readonly List<GridCoord> _pathBuffer = new List<GridCoord>();
        private readonly HashSet<GridCoord> _loopSet = new HashSet<GridCoord>();
        private readonly HashSet<GridCoord> _removedSet = new HashSet<GridCoord>();
        private readonly Dictionary<string, int> _plays = new Dictionary<string, int>();
        private readonly Dictionary<GridCoord, bool> _bridgeHorizontal = new Dictionary<GridCoord, bool>();

        public PathService(GridMap grid, RouteService routes, BuildService build, EnemyService enemies, IEventBus bus)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _routes = routes ?? throw new ArgumentNullException(nameof(routes));
            _build = build ?? throw new ArgumentNullException(nameof(build));
            _enemies = enemies ?? throw new ArgumentNullException(nameof(enemies));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        }

        public int PlaysOf(CardDefinition card)
        {
            return card != null && _plays.TryGetValue(card.Id, out var count) ? count : 0;
        }

        /// <summary>False once the card was played maxStacks times (0 = no limit).</summary>
        public bool CanTake(CardDefinition card)
        {
            return card != null && card.Type == CardType.Path && card.Path != null
                   && (card.MaxStacks <= 0 || PlaysOf(card) < card.MaxStacks);
        }

        /// <summary>Bridge deck direction for Bridge and Crossing cells: true = it runs east-west.</summary>
        public bool TryGetBridgeAxis(GridCoord cell, out bool horizontal)
        {
            return _bridgeHorizontal.TryGetValue(cell, out horizontal);
        }

        /// <summary>
        /// The plan for the pointer. Over a straight road cell the loop goes on the side of the cell the pointer is on;
        /// over free ground, the nearest straight road within <c>depth</c> cells is used and the loop bulges towards the pointer.
        /// </summary>
        public PathPlan Resolve(CardDefinition card, GridCoord hovered, Vec2 pointer)
        {
            if (card?.Path == null)
            {
                throw new ArgumentException("Not a Path card.", nameof(card));
            }

            if (_grid.InBounds(hovered) && _grid.Get(hovered) == CellType.Road)
            {
                var vertical = _grid.IsWalkable(hovered.Neighbour(0)) && _grid.IsWalkable(hovered.Neighbour(2));
                var horizontal = _grid.IsWalkable(hovered.Neighbour(1)) && _grid.IsWalkable(hovered.Neighbour(3));
                if (vertical == horizontal)
                {
                    return Fail(card, hovered, PathPlacementError.NotStraight);
                }

                var side = vertical
                    ? (pointer.X >= hovered.X ? 1 : 3)
                    : (pointer.Y >= hovered.Y ? 0 : 2);
                return Plan(card, hovered, side);
            }

            PathPlan fallback = null;
            for (var distance = 1; distance <= card.Path.Depth; distance++)
            {
                for (var direction = 0; direction < GridCoord.NeighbourCount; direction++)
                {
                    var cell = hovered.Offset(direction, distance);
                    if (!_grid.InBounds(cell) || _grid.Get(cell) != CellType.Road)
                    {
                        continue;
                    }

                    var plan = Plan(card, cell, GridCoord.Opposite(direction));
                    if (plan.IsValid)
                    {
                        return plan;
                    }

                    if (fallback == null && plan.Loop.Count > 0)
                    {
                        fallback = plan;
                    }
                }

                if (fallback != null)
                {
                    return fallback;
                }
            }

            return Fail(card, hovered, PathPlacementError.NotOnRoad);
        }

        /// <summary>The plan for the stretch centred on <paramref name="anchor"/> with the loop towards <paramref name="side"/>.</summary>
        public PathPlan Plan(CardDefinition card, GridCoord anchor, int side)
        {
            var shape = card?.Path ?? throw new ArgumentException("Not a Path card.", nameof(card));
            var plan = new PathPlan(card, anchor, side);
            var along = GridCoord.IsHorizontal(side) ? 0 : 1; // The stretch runs perpendicular to the side.
            var back = GridCoord.Opposite(along);
            var half = (shape.Span - 1) / 2;
            var start = anchor.Offset(back, half + 1);
            var end = anchor.Offset(along, half + 1);

            for (var k = -half; k <= half; k++)
            {
                plan.Stretch.Add(anchor.Offset(along, k));
            }

            for (var k = 1; k <= shape.Depth; k++)
            {
                plan.Loop.Add(start.Offset(side, k));
            }

            var far = start.Offset(side, shape.Depth);
            for (var j = 1; j <= shape.Span + 1; j++)
            {
                plan.Loop.Add(far.Offset(along, j));
            }

            for (var k = shape.Depth - 1; k >= 1; k--)
            {
                plan.Loop.Add(end.Offset(side, k));
            }

            if (shape.Kind != PathKind.Junction)
            {
                plan.Removed.AddRange(plan.Stretch);
            }

            plan.Error = Validate(plan, shape, start, end);
            return plan;
        }

        public bool HasAnyPlacement(CardDefinition card)
        {
            return FindPlacements(card, true).Count > 0;
        }

        /// <summary>Every valid placement of the card (dev auto-play, tests).</summary>
        public List<PathPlan> FindPlacements(CardDefinition card)
        {
            return FindPlacements(card, false);
        }

        /// <summary>Changes the roads, records the junction, reroutes the enemies. False if the plan is not valid.</summary>
        public bool Apply(PathPlan plan)
        {
            if (plan == null || !plan.IsValid)
            {
                return false;
            }

            var changed = new List<GridCoord>();
            foreach (var cell in plan.Removed)
            {
                _grid.Set(cell, CellType.Empty);
                changed.Add(cell);
            }

            for (var i = 0; i < plan.Loop.Count; i++)
            {
                var cell = plan.Loop[i];
                var type = plan.LoopTypes[i];
                _grid.Set(cell, type);
                changed.Add(cell);
                if (type == CellType.Bridge || type == CellType.Crossing)
                {
                    var previous = i == 0 ? StartOf(plan) : plan.Loop[i - 1];
                    _bridgeHorizontal[cell] = GridCoord.IsHorizontal(GridCoord.DirectionBetween(previous, cell));
                }
            }

            if (plan.Card.Path.Kind == PathKind.Junction)
            {
                _routes.AddJunction(new Junction(plan.Stretch.ToArray(), plan.Loop.ToArray()));
            }

            if (!_routes.Recalculate())
            {
                // Validate() checked every spawn on the same grid: this cannot happen.
                throw new InvalidOperationException("A validated Path card cut a route.");
            }

            _plays[plan.Card.Id] = PlaysOf(plan.Card) + 1;
            _enemies.RerouteGround();
            _bus.Publish(new RoadsChanged { Cells = changed, Card = plan.Card });
            return true;
        }

        private List<PathPlan> FindPlacements(CardDefinition card, bool firstOnly)
        {
            var found = new List<PathPlan>();
            if (!CanTake(card))
            {
                return found;
            }

            for (var i = 0; i < _grid.CellCount; i++)
            {
                var cell = _grid.FromIndex(i);
                if (_grid.Get(cell) != CellType.Road)
                {
                    continue;
                }

                for (var side = 0; side < GridCoord.NeighbourCount; side++)
                {
                    var plan = Plan(card, cell, side);
                    if (plan.IsValid)
                    {
                        found.Add(plan);
                        if (firstOnly)
                        {
                            return found;
                        }
                    }
                }
            }

            return found;
        }

        private PathPlacementError Validate(PathPlan plan, PathCardDefinition shape, GridCoord start, GridCoord end)
        {
            // 1. The stretch: straight plain road, entered and left through walkable cells, no side branches.
            if (!_grid.IsWalkable(start) || !_grid.IsWalkable(end)
                || _grid.Get(start) == CellType.Crossing || _grid.Get(end) == CellType.Crossing)
            {
                return PathPlacementError.NotStraight;
            }

            foreach (var cell in plan.Stretch)
            {
                if (!_grid.InBounds(cell) || _grid.Get(cell) != CellType.Road
                    || _grid.IsWalkable(cell.Neighbour(plan.Side))
                    || _grid.IsWalkable(cell.Neighbour(GridCoord.Opposite(plan.Side))))
                {
                    return PathPlacementError.NotStraight;
                }

                if (_routes.IsJunctionCell(cell))
                {
                    return PathPlacementError.CutsJunction;
                }
            }

            // 2. Each loop cell: free ground, or (bridge cards) an obstacle or a road crossed straight on.
            var canBridge = shape.Kind == PathKind.Bridge;
            for (var i = 0; i < plan.Loop.Count; i++)
            {
                var cell = plan.Loop[i];
                if (!_grid.InBounds(cell))
                {
                    plan.LoopTypes.Clear();
                    return PathPlacementError.OutOfBounds;
                }

                var previous = i == 0 ? start : plan.Loop[i - 1];
                var next = i == plan.Loop.Count - 1 ? end : plan.Loop[i + 1];
                var type = LoopCellType(cell, previous, next, i, plan.Loop.Count, canBridge);
                if (type == CellType.Empty)
                {
                    plan.LoopTypes.Clear();
                    return PathPlacementError.CellNotFree;
                }

                plan.LoopTypes.Add(type);
            }

            // 3. No contact with other roads: every walkable neighbour of a loop cell must be the cell before or after it
            //    (or, on a crossing, the road it passes over).
            _loopSet.Clear();
            _loopSet.UnionWith(plan.Loop);
            _removedSet.Clear();
            _removedSet.UnionWith(plan.Removed);
            for (var i = 0; i < plan.Loop.Count; i++)
            {
                var cell = plan.Loop[i];
                var previous = i == 0 ? start : plan.Loop[i - 1];
                var next = i == plan.Loop.Count - 1 ? end : plan.Loop[i + 1];
                for (var direction = 0; direction < GridCoord.NeighbourCount; direction++)
                {
                    var neighbour = cell.Neighbour(direction);
                    if (neighbour == previous || neighbour == next || !IsWalkableAfter(neighbour))
                    {
                        continue;
                    }

                    var crossedRoad = plan.LoopTypes[i] == CellType.Crossing
                                      && GridCoord.IsHorizontal(direction) != GridCoord.IsHorizontal(GridCoord.DirectionBetween(previous, cell));
                    if (!crossedRoad)
                    {
                        return PathPlacementError.TouchesRoad;
                    }
                }
            }

            // 4. Every spawn must still reach the base.
            var after = _grid.Clone();
            foreach (var cell in plan.Removed)
            {
                after.Set(cell, CellType.Empty);
            }

            for (var i = 0; i < plan.Loop.Count; i++)
            {
                after.Set(plan.Loop[i], plan.LoopTypes[i]);
            }

            foreach (var spawn in _routes.Spawns)
            {
                if (!_pathfinder.TryFindPath(after, spawn.Cell, _routes.BaseCell, _pathBuffer))
                {
                    return PathPlacementError.CutsRoute;
                }
            }

            return PathPlacementError.None;
        }

        /// <summary>What the loop cell becomes, or Empty if the loop cannot pass there.</summary>
        private CellType LoopCellType(GridCoord cell, GridCoord previous, GridCoord next, int index, int count, bool canBridge)
        {
            var type = _grid.Get(cell);
            if (type == CellType.Empty)
            {
                return _build.TryGetTowerAt(cell, out _) ? CellType.Empty : CellType.Road;
            }

            if (!canBridge)
            {
                return CellType.Empty;
            }

            if (type == CellType.Blocked)
            {
                return CellType.Bridge;
            }

            // Over a road: only straight across a straight road, never at the ends of the loop or on a junction.
            if (type != CellType.Road || index == 0 || index == count - 1 || _routes.IsJunctionCell(cell))
            {
                return CellType.Empty;
            }

            var direction = GridCoord.DirectionBetween(previous, cell);
            if (direction != GridCoord.DirectionBetween(cell, next))
            {
                return CellType.Empty;
            }

            var roadAxis = GridCoord.IsHorizontal(direction) ? 0 : 1;
            var straightRoad = _grid.IsWalkable(cell.Neighbour(roadAxis))
                               && _grid.IsWalkable(cell.Neighbour(GridCoord.Opposite(roadAxis)))
                               && !_grid.IsWalkable(cell.Neighbour(direction))
                               && !_grid.IsWalkable(cell.Neighbour(GridCoord.Opposite(direction)));
            return straightRoad ? CellType.Crossing : CellType.Empty;
        }

        private bool IsWalkableAfter(GridCoord cell)
        {
            if (_loopSet.Contains(cell))
            {
                return true;
            }

            return !_removedSet.Contains(cell) && _grid.IsWalkable(cell);
        }

        private static GridCoord StartOf(PathPlan plan)
        {
            var along = GridCoord.IsHorizontal(plan.Side) ? 0 : 1;
            return plan.Anchor.Offset(GridCoord.Opposite(along), (plan.Card.Path.Span - 1) / 2 + 1);
        }

        private static PathPlan Fail(CardDefinition card, GridCoord cell, PathPlacementError error)
        {
            return new PathPlan(card, cell, GridCoord.NoDirection) { Error = error };
        }
    }
}
