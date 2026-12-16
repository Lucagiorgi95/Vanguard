using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Mathematics;
using Game.Core.Pathfinding;

namespace Game.Core.Battle
{
    /// <summary>
    /// A fork made by a T junction card: the original straight stretch and the loop around it.
    /// Ground enemies take one branch or the other in turn.
    /// </summary>
    public sealed class Junction
    {
        public Junction(IReadOnlyList<GridCoord> straight, IReadOnlyList<GridCoord> loop)
        {
            Straight = straight ?? throw new ArgumentNullException(nameof(straight));
            Loop = loop ?? throw new ArgumentNullException(nameof(loop));
        }

        public IReadOnlyList<GridCoord> Straight { get; }

        public IReadOnlyList<GridCoord> Loop { get; }

        public bool Contains(GridCoord cell)
        {
            foreach (var c in Straight)
            {
                if (c == cell)
                {
                    return true;
                }
            }

            foreach (var c in Loop)
            {
                if (c == cell)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Ground routes from every spawn to the base (A*), and straight air routes.
    /// With junctions on the map each spawn has several route variants: bit j of the variant says which
    /// branch of junction j the enemy takes (0 = straight, 1 = loop). Spawned enemies get consecutive
    /// variants, so they split in turn. Call <see cref="Recalculate"/> whenever the roads change.
    /// </summary>
    public sealed class RouteService
    {
        private readonly GridMap _grid;
        private readonly IReadOnlyList<SpawnDefinition> _spawns;
        private readonly GridCoord _baseCell;
        private readonly IEventBus _bus;
        private readonly Pathfinder _pathfinder = new Pathfinder();
        private readonly List<Junction> _junctions = new List<Junction>();
        private readonly Dictionary<(string, int), Route> _routes = new Dictionary<(string, int), Route>();
        private readonly Dictionary<int, bool[]> _masks = new Dictionary<int, bool[]>();
        private readonly Dictionary<string, Route> _airRoutes = new Dictionary<string, Route>();
        private readonly Dictionary<string, int> _spawnCounters = new Dictionary<string, int>();
        private readonly List<GridCoord> _pathBuffer = new List<GridCoord>();

        public RouteService(GridMap grid, IReadOnlyList<SpawnDefinition> spawns, GridCoord baseCell, IEventBus bus)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _spawns = spawns ?? throw new ArgumentNullException(nameof(spawns));
            _baseCell = baseCell;
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            foreach (var spawn in spawns)
            {
                _airRoutes[spawn.Id] = new Route(new[] { spawn.Cell, baseCell });
            }
        }

        public GridCoord BaseCell => _baseCell;

        public IReadOnlyList<SpawnDefinition> Spawns => _spawns;

        public IReadOnlyList<Junction> Junctions => _junctions;

        /// <summary>Number of distinct route variants per spawn (2 ^ junctions).</summary>
        public int VariantCount => 1 << _junctions.Count;

        /// <summary>Registers a fork. Call <see cref="Recalculate"/> afterwards.</summary>
        public void AddJunction(Junction junction)
        {
            _junctions.Add(junction ?? throw new ArgumentNullException(nameof(junction)));
        }

        /// <summary>True if the cell belongs to either branch of a junction.</summary>
        public bool IsJunctionCell(GridCoord cell)
        {
            foreach (var junction in _junctions)
            {
                if (junction.Contains(cell))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Recomputes every route. Returns false (keeping the old routes) if any spawn is cut off.</summary>
        public bool Recalculate()
        {
            var fresh = new Dictionary<string, Route>();
            foreach (var spawn in _spawns)
            {
                if (!_pathfinder.TryFindPath(_grid, spawn.Cell, _baseCell, _pathBuffer))
                {
                    return false;
                }

                fresh.Add(spawn.Id, new Route(_pathBuffer));
            }

            _routes.Clear();
            _masks.Clear();
            foreach (var pair in fresh)
            {
                // Variant 0 without junctions is exactly the shortest path.
                if (_junctions.Count == 0)
                {
                    _routes.Add((pair.Key, 0), pair.Value);
                }
            }

            _bus.Publish(new RoutesChanged());
            return true;
        }

        /// <summary>Route variant 0 of the spawn.</summary>
        public bool TryGetRoute(string spawnId, out Route route)
        {
            return TryGetRoute(spawnId, 0, out route);
        }

        public bool TryGetRoute(string spawnId, int variant, out Route route)
        {
            variant = Normalize(variant);
            if (_routes.TryGetValue((spawnId, variant), out route))
            {
                return true;
            }

            var spawn = FindSpawn(spawnId);
            if (spawn == null || !TryPath(spawn.Cell, GridCoord.NoDirection, variant))
            {
                route = null;
                return false;
            }

            route = new Route(_pathBuffer);
            _routes.Add((spawnId, variant), route);
            return true;
        }

        /// <summary>The variant for the next enemy leaving this spawn (consecutive enemies alternate).</summary>
        public int NextVariant(string spawnId)
        {
            _spawnCounters.TryGetValue(spawnId, out var count);
            _spawnCounters[spawnId] = count + 1;
            return Normalize(count);
        }

        /// <summary>Straight line from the spawn to the base, for flying enemies.</summary>
        public bool TryGetAirRoute(string spawnId, out Route route)
        {
            return _airRoutes.TryGetValue(spawnId, out route);
        }

        /// <summary>
        /// A ground route from <paramref name="cell"/> to the base, optionally preceded by a free start point.
        /// <paramref name="length"/> includes the stretch from the start point.
        /// </summary>
        public bool TryRouteFrom(GridCoord cell, int heading, int variant, Vec2? start, out Route route, out float length)
        {
            route = null;
            length = float.MaxValue;
            if (!TryPath(cell, heading, Normalize(variant)))
            {
                return false;
            }

            route = new Route(_pathBuffer, start);
            length = route.TotalLength;
            return true;
        }

        /// <summary>
        /// New route for a ground walker caught on the road when it changed. It continues from where it stands:
        /// towards the cell ahead or back to the cell behind, whichever gives the shorter trip to the base;
        /// if both cells are gone, to the nearest walkable cell. Null if nothing reaches the base.
        /// </summary>
        public Route RerouteFrom(Route current, float distance, Vec2 position, int variant)
        {
            current.GetNeighbourCells(distance, out var behind, out var hasBehind, out var ahead);
            Route best = null;
            var bestLength = float.MaxValue;
            if (_grid.IsWalkable(ahead))
            {
                var heading = hasBehind ? GridCoord.DirectionBetween(behind, ahead) : GridCoord.NoDirection;
                Consider(ahead, heading, variant, position, ref best, ref bestLength);
            }

            if (hasBehind && _grid.IsWalkable(behind) && behind != ahead)
            {
                Consider(behind, GridCoord.DirectionBetween(ahead, behind), variant, position, ref best, ref bestLength);
            }

            if (best != null)
            {
                return best;
            }

            // Both neighbours were removed: walk off the old road to the nearest walkable cell.
            var nearest = GridCoord.NoDirection;
            var nearestDistance = float.MaxValue;
            for (var i = 0; i < _grid.CellCount; i++)
            {
                var cell = _grid.FromIndex(i);
                var d = Vec2.Distance(position, new Vec2(cell.X, cell.Y));
                if (_grid.IsWalkable(cell) && d < nearestDistance)
                {
                    nearest = i;
                    nearestDistance = d;
                }
            }

            if (nearest != GridCoord.NoDirection)
            {
                Consider(_grid.FromIndex(nearest), GridCoord.NoDirection, variant, position, ref best, ref bestLength);
            }

            return best;
        }

        private void Consider(GridCoord cell, int heading, int variant, Vec2 position, ref Route best, ref float bestLength)
        {
            if (TryRouteFrom(cell, heading, variant, position, out var route, out var length) && length < bestLength)
            {
                best = route;
                bestLength = length;
            }
        }

        /// <summary>Path with the junction mask of the variant; falls back to the plain shortest path.</summary>
        private bool TryPath(GridCoord from, int heading, int variant)
        {
            if (_junctions.Count > 0
                && _pathfinder.TryFindPath(_grid, from, _baseCell, _pathBuffer, heading, MaskFor(variant)))
            {
                return true;
            }

            return _pathfinder.TryFindPath(_grid, from, _baseCell, _pathBuffer, heading, null);
        }

        private bool[] MaskFor(int variant)
        {
            if (_masks.TryGetValue(variant, out var mask))
            {
                return mask;
            }

            mask = new bool[_grid.CellCount];
            for (var j = 0; j < _junctions.Count; j++)
            {
                var takesLoop = ((variant >> j) & 1) == 1;
                foreach (var cell in takesLoop ? _junctions[j].Straight : _junctions[j].Loop)
                {
                    mask[_grid.ToIndex(cell)] = true;
                }
            }

            _masks.Add(variant, mask);
            return mask;
        }

        private int Normalize(int variant)
        {
            return ((variant % VariantCount) + VariantCount) % VariantCount;
        }

        private SpawnDefinition FindSpawn(string spawnId)
        {
            foreach (var spawn in _spawns)
            {
                if (spawn.Id == spawnId)
                {
                    return spawn;
                }
            }

            return null;
        }
    }
}
