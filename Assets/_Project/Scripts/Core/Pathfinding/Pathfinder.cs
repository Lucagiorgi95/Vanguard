using System;
using System.Collections.Generic;
using Game.Core.Grid;

namespace Game.Core.Pathfinding
{
    /// <summary>
    /// A* on the grid, 4-connected, uniform cost 1 per step, Manhattan heuristic (admissible, so paths are shortest).
    /// Deterministic: ties are broken by the lower heuristic, then by insertion order,
    /// and neighbours are visited in a fixed order (N, E, S, W).
    /// Crossing cells (a bridge over a road) can only be left in the direction they were entered:
    /// for them the search state is (cell, heading); every other cell has a single state.
    /// The instance reuses its buffers: one Pathfinder per thread, no allocations after warm-up.
    /// </summary>
    public sealed class Pathfinder
    {
        private const int Unvisited = -1;
        private const int StepCost = 1;

        // States per cell: one per heading (crossings only) plus one "any heading" state.
        private const int StatesPerCell = GridCoord.NeighbourCount + 1;
        private const int AnyHeading = GridCoord.NeighbourCount;

        private readonly MinHeap _open = new MinHeap();
        private int[] _costFromStart = Array.Empty<int>();
        private int[] _cameFrom = Array.Empty<int>();
        private bool[] _closed = Array.Empty<bool>();

        /// <summary>Finds a walkable path from start to goal (both included) and writes it into <paramref name="path"/>.</summary>
        public bool TryFindPath(GridMap map, GridCoord start, GridCoord goal, List<GridCoord> path)
        {
            return TryFindPath(map, start, goal, path, GridCoord.NoDirection, null);
        }

        /// <param name="startHeading">Direction the walker is already moving in (matters if it starts on a crossing).</param>
        /// <param name="blocked">Optional per-cell mask (index = <see cref="GridMap.ToIndex"/>) of cells to avoid.</param>
        public bool TryFindPath(GridMap map, GridCoord start, GridCoord goal, List<GridCoord> path, int startHeading, bool[] blocked)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }

            path.Clear();
            if (!IsOpen(map, start, blocked) || !IsOpen(map, goal, blocked))
            {
                return false;
            }

            PrepareBuffers(map.CellCount * StatesPerCell);
            var goalIndex = map.ToIndex(goal);
            var startState = StateOf(map, start, startHeading);
            _costFromStart[startState] = 0;
            _open.Push(startState, GridCoord.ManhattanDistance(start, goal), GridCoord.ManhattanDistance(start, goal));

            while (_open.TryPop(out var current))
            {
                if (_closed[current])
                {
                    continue; // Stale heap entry: a cheaper one was already expanded.
                }

                _closed[current] = true;
                var currentIndex = current / StatesPerCell;
                if (currentIndex == goalIndex)
                {
                    Reconstruct(map, current, path);
                    return true;
                }

                var currentCell = map.FromIndex(currentIndex);
                var heading = current % StatesPerCell;
                var onCrossing = map.Get(currentCell) == CellType.Crossing && heading != AnyHeading;
                for (var direction = 0; direction < GridCoord.NeighbourCount; direction++)
                {
                    if (onCrossing && direction != heading)
                    {
                        continue; // No turning on a crossing.
                    }

                    var next = currentCell.Neighbour(direction);
                    if (!IsOpen(map, next, blocked))
                    {
                        continue;
                    }

                    var nextState = StateOf(map, next, direction);
                    if (_closed[nextState])
                    {
                        continue;
                    }

                    var tentative = _costFromStart[current] + StepCost;
                    if (tentative >= _costFromStart[nextState])
                    {
                        continue;
                    }

                    _costFromStart[nextState] = tentative;
                    _cameFrom[nextState] = current;
                    var heuristic = GridCoord.ManhattanDistance(next, goal);
                    _open.Push(nextState, tentative + heuristic, heuristic);
                }
            }

            return false;
        }

        /// <summary>Convenience overload for validation code that only needs a yes/no answer.</summary>
        public bool HasPath(GridMap map, GridCoord start, GridCoord goal)
        {
            return TryFindPath(map, start, goal, new List<GridCoord>());
        }

        private static bool IsOpen(GridMap map, GridCoord cell, bool[] blocked)
        {
            return map.IsWalkable(cell) && (blocked == null || !blocked[map.ToIndex(cell)]);
        }

        /// <summary>Crossings remember the heading they were entered with; other cells do not care.</summary>
        private static int StateOf(GridMap map, GridCoord cell, int heading)
        {
            var slot = map.Get(cell) == CellType.Crossing && heading != GridCoord.NoDirection ? heading : AnyHeading;
            return map.ToIndex(cell) * StatesPerCell + slot;
        }

        private void PrepareBuffers(int stateCount)
        {
            if (_costFromStart.Length < stateCount)
            {
                _costFromStart = new int[stateCount];
                _cameFrom = new int[stateCount];
                _closed = new bool[stateCount];
            }

            for (var i = 0; i < stateCount; i++)
            {
                _costFromStart[i] = int.MaxValue;
                _cameFrom[i] = Unvisited;
                _closed[i] = false;
            }

            _open.Clear();
        }

        private void Reconstruct(GridMap map, int goalState, List<GridCoord> path)
        {
            for (var state = goalState; state != Unvisited; state = _cameFrom[state])
            {
                path.Add(map.FromIndex(state / StatesPerCell));
            }

            path.Reverse();
        }

        /// <summary>Binary min-heap ordered by (f, h, insertion order).</summary>
        private sealed class MinHeap
        {
            private readonly List<Entry> _items = new List<Entry>();
            private int _sequence;

            public void Clear()
            {
                _items.Clear();
                _sequence = 0;
            }

            public void Push(int node, int totalCost, int heuristic)
            {
                _items.Add(new Entry(node, totalCost, heuristic, _sequence++));
                var child = _items.Count - 1;
                while (child > 0)
                {
                    var parent = (child - 1) / 2;
                    if (!Less(_items[child], _items[parent]))
                    {
                        break;
                    }

                    Swap(child, parent);
                    child = parent;
                }
            }

            public bool TryPop(out int node)
            {
                if (_items.Count == 0)
                {
                    node = default;
                    return false;
                }

                node = _items[0].Node;
                var last = _items.Count - 1;
                _items[0] = _items[last];
                _items.RemoveAt(last);

                var parent = 0;
                while (true)
                {
                    var left = parent * 2 + 1;
                    if (left >= _items.Count)
                    {
                        break;
                    }

                    var right = left + 1;
                    var smallest = right < _items.Count && Less(_items[right], _items[left]) ? right : left;
                    if (!Less(_items[smallest], _items[parent]))
                    {
                        break;
                    }

                    Swap(parent, smallest);
                    parent = smallest;
                }

                return true;
            }

            private static bool Less(Entry a, Entry b)
            {
                if (a.TotalCost != b.TotalCost)
                {
                    return a.TotalCost < b.TotalCost;
                }

                if (a.Heuristic != b.Heuristic)
                {
                    return a.Heuristic < b.Heuristic;
                }

                return a.Sequence < b.Sequence;
            }

            private void Swap(int a, int b)
            {
                var temp = _items[a];
                _items[a] = _items[b];
                _items[b] = temp;
            }

            private readonly struct Entry
            {
                public readonly int Node;
                public readonly int TotalCost;
                public readonly int Heuristic;
                public readonly int Sequence;

                public Entry(int node, int totalCost, int heuristic, int sequence)
                {
                    Node = node;
                    TotalCost = totalCost;
                    Heuristic = heuristic;
                    Sequence = sequence;
                }
            }
        }
    }
}
