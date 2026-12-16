using System;
using System.Collections.Generic;
using Game.Core.Grid;
using Game.Core.Mathematics;

namespace Game.Core.Battle
{
    /// <summary>
    /// A path through cell centres, parametrised by travelled distance (in cells).
    /// Enemies only store a distance; the route turns it into a position and a heading.
    /// A route may start at a free point (where an enemy stood when the roads changed) before its first cell.
    /// </summary>
    public sealed class Route
    {
        // Below this distance a free start point coincides with the first cell and is dropped.
        private const float SamePointDistance = 0.001f;

        private readonly Vec2[] _points;

        // 1 if _points[0] is the free start point, 0 otherwise.
        private readonly int _cellOffset;

        // _cumulative[i] = distance from the start to _points[i].
        private readonly float[] _cumulative;

        public Route(IReadOnlyList<GridCoord> cells)
            : this(cells, null)
        {
        }

        /// <param name="start">Optional free start point, walked in a straight line to the first cell.</param>
        public Route(IReadOnlyList<GridCoord> cells, Vec2? start)
        {
            if (cells == null || cells.Count == 0)
            {
                throw new ArgumentException("A route needs at least one cell.", nameof(cells));
            }

            var first = ToPoint(cells[0]);
            _cellOffset = start.HasValue && Vec2.Distance(start.Value, first) > SamePointDistance ? 1 : 0;
            var count = cells.Count + _cellOffset;
            _points = new Vec2[count];
            _cumulative = new float[count];
            if (_cellOffset == 1)
            {
                _points[0] = start.Value;
            }

            var cellList = new GridCoord[cells.Count];
            for (var i = 0; i < cells.Count; i++)
            {
                cellList[i] = cells[i];
                _points[i + _cellOffset] = ToPoint(cells[i]);
            }

            for (var i = 1; i < count; i++)
            {
                _cumulative[i] = _cumulative[i - 1] + Vec2.Distance(_points[i - 1], _points[i]);
            }

            Cells = cellList;
        }

        public IReadOnlyList<GridCoord> Cells { get; }

        public float TotalLength => _cumulative[_cumulative.Length - 1];

        public Vec2 Start => _points[0];

        public Vec2 End => _points[_points.Length - 1];

        /// <summary>Position and unit heading at the given distance (clamped to the route).</summary>
        public void Sample(float distance, out Vec2 position, out Vec2 direction)
        {
            if (_points.Length == 1)
            {
                position = _points[0];
                direction = Vec2.Zero;
                return;
            }

            if (distance <= 0f)
            {
                position = _points[0];
                direction = (_points[1] - _points[0]).Normalized;
                return;
            }

            var last = _points.Length - 1;
            if (distance >= TotalLength)
            {
                position = _points[last];
                direction = (_points[last] - _points[last - 1]).Normalized;
                return;
            }

            var segment = FindSegment(distance);
            var segmentLength = _cumulative[segment + 1] - _cumulative[segment];
            var t = (distance - _cumulative[segment]) / segmentLength;
            position = Vec2.Lerp(_points[segment], _points[segment + 1], t);
            direction = (_points[segment + 1] - _points[segment]).Normalized;
        }

        /// <summary>
        /// The cells just behind and just ahead of the given distance. <paramref name="behind"/> is false while
        /// the walker is still on the way from the free start point to the first cell.
        /// </summary>
        public void GetNeighbourCells(float distance, out GridCoord behind, out bool hasBehind, out GridCoord ahead)
        {
            if (_points.Length == 1 || distance >= TotalLength)
            {
                behind = Cells[Cells.Count - 1];
                hasBehind = true;
                ahead = behind;
                return;
            }

            var segment = distance <= 0f ? 0 : FindSegment(distance);
            ahead = Cells[segment + 1 - _cellOffset];
            hasBehind = segment >= _cellOffset;
            behind = hasBehind ? Cells[segment - _cellOffset] : ahead;
        }

        private static Vec2 ToPoint(GridCoord cell)
        {
            return new Vec2(cell.X, cell.Y);
        }

        /// <summary>Index i of the segment [i, i+1] that contains the distance (binary search).</summary>
        private int FindSegment(float distance)
        {
            var low = 0;
            var high = _cumulative.Length - 2;
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                if (_cumulative[mid] <= distance)
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return low;
        }
    }
}
