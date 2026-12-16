using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Pathfinding;

namespace Game.Core.Battle
{
    /// <summary>
    /// Computes the ground route from every spawn to the base with A*.
    /// Call <see cref="Recalculate"/> whenever the roads change (Path cards, M4).
    /// </summary>
    public sealed class RouteService
    {
        private readonly GridMap _grid;
        private readonly IReadOnlyList<SpawnDefinition> _spawns;
        private readonly GridCoord _baseCell;
        private readonly IEventBus _bus;
        private readonly Pathfinder _pathfinder = new Pathfinder();
        private readonly Dictionary<string, Route> _routes = new Dictionary<string, Route>();
        private readonly List<GridCoord> _pathBuffer = new List<GridCoord>();

        public RouteService(GridMap grid, IReadOnlyList<SpawnDefinition> spawns, GridCoord baseCell, IEventBus bus)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            _spawns = spawns ?? throw new ArgumentNullException(nameof(spawns));
            _baseCell = baseCell;
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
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
            foreach (var pair in fresh)
            {
                _routes.Add(pair.Key, pair.Value);
            }

            _bus.Publish(new RoutesChanged());
            return true;
        }

        public bool TryGetRoute(string spawnId, out Route route)
        {
            return _routes.TryGetValue(spawnId, out route);
        }
    }
}
