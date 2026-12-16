using System;
using System.Collections.Generic;
using Game.Core.Data;

namespace Game.Core.Grid
{
    /// <summary>Turns a <see cref="MapDefinition"/> into a <see cref="GridMap"/>.</summary>
    public static class MapBuilder
    {
        /// <summary>
        /// Builds the grid. Expects validated data (see DataValidator) and throws on malformed roads.
        /// Paint order: roads, then obstacles, then spawns and base (these override roads).
        /// </summary>
        public static GridMap Build(MapDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            var map = new GridMap(definition.Width, definition.Height);
            var cells = new List<GridCoord>();
            foreach (var road in definition.Roads)
            {
                if (!TryExpandPolyline(road, cells, out var error))
                {
                    throw new InvalidOperationException($"Map '{definition.Id}': {error}");
                }

                foreach (var cell in cells)
                {
                    map.Set(cell, CellType.Road);
                }
            }

            foreach (var cell in definition.Blocked)
            {
                map.Set(cell, CellType.Blocked);
            }

            foreach (var spawn in definition.Spawns)
            {
                map.Set(spawn.Cell, CellType.Spawn);
            }

            map.Set(definition.Base, CellType.Base);
            return map;
        }

        /// <summary>
        /// Expands waypoints joined by horizontal/vertical segments into the full list of cells,
        /// endpoints included, without duplicates at the corners.
        /// </summary>
        public static bool TryExpandPolyline(IReadOnlyList<GridCoord> waypoints, List<GridCoord> cells, out string error)
        {
            cells.Clear();
            if (waypoints == null || waypoints.Count < 2)
            {
                error = "a road needs at least 2 waypoints";
                return false;
            }

            cells.Add(waypoints[0]);
            for (var i = 1; i < waypoints.Count; i++)
            {
                var from = waypoints[i - 1];
                var to = waypoints[i];
                if (from == to)
                {
                    error = $"waypoint {i} repeats {to}";
                    return false;
                }

                if (from.X != to.X && from.Y != to.Y)
                {
                    error = $"segment {from} -> {to} is diagonal; roads must be horizontal or vertical";
                    return false;
                }

                var stepX = Math.Sign(to.X - from.X);
                var stepY = Math.Sign(to.Y - from.Y);
                var cell = from;
                while (cell != to)
                {
                    cell = new GridCoord(cell.X + stepX, cell.Y + stepY);
                    cells.Add(cell);
                }
            }

            error = null;
            return true;
        }
    }
}
