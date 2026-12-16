using System;

namespace Game.Core.Grid
{
    /// <summary>
    /// Integer cell coordinate. X grows to the east (world +X), Y grows to the north (world +Z).
    /// </summary>
    public readonly struct GridCoord : IEquatable<GridCoord>
    {
        /// <summary>Number of orthogonal neighbours (enemies move in 4 directions only).</summary>
        public const int NeighbourCount = 4;

        public readonly int X;
        public readonly int Y;

        public GridCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>
        /// Orthogonal neighbour in a fixed order (N, E, S, W). The fixed order keeps A* deterministic.
        /// </summary>
        public GridCoord Neighbour(int direction)
        {
            switch (direction)
            {
                case 0: return new GridCoord(X, Y + 1);
                case 1: return new GridCoord(X + 1, Y);
                case 2: return new GridCoord(X, Y - 1);
                case 3: return new GridCoord(X - 1, Y);
                default: throw new ArgumentOutOfRangeException(nameof(direction), direction, "Direction must be 0..3.");
            }
        }

        public static int ManhattanDistance(GridCoord a, GridCoord b)
        {
            return Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
        }

        public bool Equals(GridCoord other)
        {
            return X == other.X && Y == other.Y;
        }

        public override bool Equals(object obj)
        {
            return obj is GridCoord other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (X * 397) ^ Y;
            }
        }

        public static bool operator ==(GridCoord a, GridCoord b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(GridCoord a, GridCoord b)
        {
            return !a.Equals(b);
        }

        public override string ToString()
        {
            return $"[{X},{Y}]";
        }
    }
}
