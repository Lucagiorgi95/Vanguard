using System;
using System.Collections.Generic;
using Game.Core.Grid;

namespace Game.Core.Pathfinding
{
    /// <summary>
    /// A* on the grid, 4-connected, uniform cost 1 per step, Manhattan heuristic (admissible, so paths are shortest).
    /// Deterministic: ties are broken by the lower heuristic, then by insertion order,
    /// and neighbours are visited in a fixed order (N, E, S, W).
    /// The instance reuses its buffers: one Pathfinder per thread, no allocations after warm-up.
    /// </summary>
    public sealed class Pathfinder
    {
        private const int Unvisited = -1;
        private const int StepCost = 1;

        private readonly MinHeap _open = new MinHeap();
        private int[] _costFromStart = Array.Empty<int>();
        private int[] _cameFrom = Array.Empty<int>();
        private bool[] _closed = Array.Empty<bool>();

        /// <summary>Finds a walkable path from start to goal (both included) and writes it into <paramref name="path"/>.</summary>
        public bool TryFindPath(GridMap map, GridCoord start, GridCoord goal, List<GridCoord> path)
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
            if (!map.IsWalkable(start) || !map.IsWalkable(goal))
            {
                return false;
            }

            PrepareBuffers(map.CellCount);
            var startIndex = map.ToIndex(start);
            var goalIndex = map.ToIndex(goal);
            _costFromStart[startIndex] = 0;
            _open.Push(startIndex, GridCoord.ManhattanDistance(start, goal), GridCoord.ManhattanDistance(start, goal));

            while (_open.TryPop(out var current))
            {
                if (_closed[current])
                {
                    continue; // Stale heap entry: a cheaper one was already expanded.
                }

                _closed[current] = true;
                if (current == goalIndex)
                {
                    Reconstruct(map, goalIndex, path);
                    return true;
                }

                var currentCell = map.FromIndex(current);
                for (var direction = 0; direction < GridCoord.NeighbourCount; direction++)
                {
                    var next = currentCell.Neighbour(direction);
                    if (!map.IsWalkable(next))
                    {
                        continue;
                    }

                    var nextIndex = map.ToIndex(next);
                    if (_closed[nextIndex])
                    {
                        continue;
                    }

                    var tentative = _costFromStart[current] + StepCost;
                    if (tentative >= _costFromStart[nextIndex])
                    {
                        continue;
                    }

                    _costFromStart[nextIndex] = tentative;
                    _cameFrom[nextIndex] = current;
                    var heuristic = GridCoord.ManhattanDistance(next, goal);
                    _open.Push(nextIndex, tentative + heuristic, heuristic);
                }
            }

            return false;
        }

        /// <summary>Convenience overload for validation code that only needs a yes/no answer.</summary>
        public bool HasPath(GridMap map, GridCoord start, GridCoord goal)
        {
            return TryFindPath(map, start, goal, new List<GridCoord>());
        }

        private void PrepareBuffers(int cellCount)
        {
            if (_costFromStart.Length < cellCount)
            {
                _costFromStart = new int[cellCount];
                _cameFrom = new int[cellCount];
                _closed = new bool[cellCount];
            }

            for (var i = 0; i < cellCount; i++)
            {
                _costFromStart[i] = int.MaxValue;
                _cameFrom[i] = Unvisited;
                _closed[i] = false;
            }

            _open.Clear();
        }

        private void Reconstruct(GridMap map, int goalIndex, List<GridCoord> path)
        {
            for (var index = goalIndex; index != Unvisited; index = _cameFrom[index])
            {
                path.Add(map.FromIndex(index));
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
