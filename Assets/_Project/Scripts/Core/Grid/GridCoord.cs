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

        /// <summary>No direction: used for "no heading yet" and for cells that are not neighbours.</summary>
        public const int NoDirection = -1;

        /// <summary>The cell <paramref name="steps"/> cells away in <paramref name="direction"/> (N, E, S, W).</summary>
        public GridCoord Offset(int direction, int steps)
        {
            switch (direction)
            {
                case 0: return new GridCoord(X, Y + steps);
                case 1: return new GridCoord(X + steps, Y);
                case 2: return new GridCoord(X, Y - steps);
                case 3: return new GridCoord(X - steps, Y);
                default: throw new ArgumentOutOfRangeException(nameof(direction), direction, "Direction must be 0..3.");
            }
        }

        public static int Opposite(int direction)
        {
            return (direction + 2) % NeighbourCount;
        }

        /// <summary>True for E/W, false for N/S.</summary>
        public static bool IsHorizontal(int direction)
        {
            return direction == 1 || direction == 3;
        }

        /// <summary>Direction of the step from <paramref name="from"/> to an orthogonal neighbour, or <see cref="NoDirection"/>.</summary>
        public static int DirectionBetween(GridCoord from, GridCoord to)
        {
            for (var direction = 0; direction < NeighbourCount; direction++)
            {
                if (from.Neighbour(direction) == to)
                {
                    return direction;
                }
            }

            return NoDirection;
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
