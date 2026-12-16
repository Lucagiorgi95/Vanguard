using System;

namespace Game.Core.Grid
{
    public enum CellType
    {
        /// <summary>Free ground: towers can be built here.</summary>
        Empty = 0,

        /// <summary>Walkable road.</summary>
        Road = 1,

        /// <summary>Obstacle: neither walkable nor buildable.</summary>
        Blocked = 2,

        /// <summary>Enemy spawn point; walkable, always on the map edge.</summary>
        Spawn = 3,

        /// <summary>The player's base; walkable (it is the destination of every route).</summary>
        Base = 4,

        /// <summary>Road raised over an obstacle by a bridge (Path card, M4). Walkable like a road.</summary>
        Bridge = 5,

        /// <summary>
        /// A bridge over another road: walkable along both roads, but whoever enters keeps going straight
        /// (no turning from one road onto the other).
        /// </summary>
        Crossing = 6,
    }

    /// <summary>Rectangular grid of cells. Pure data: it knows nothing about rendering.</summary>
    public sealed class GridMap
    {
        private readonly CellType[] _cells;

        public GridMap(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), $"Grid size must be positive, was {width}x{height}.");
            }

            Width = width;
            Height = height;
            _cells = new CellType[width * height];
        }

        public int Width { get; }

        public int Height { get; }

        public int CellCount => _cells.Length;

        public static bool IsWalkableType(CellType type)
        {
            return type == CellType.Road || type == CellType.Spawn || type == CellType.Base
                || type == CellType.Bridge || type == CellType.Crossing;
        }

        public bool InBounds(GridCoord cell)
        {
            return cell.X >= 0 && cell.X < Width && cell.Y >= 0 && cell.Y < Height;
        }

        public bool IsOnEdge(GridCoord cell)
        {
            return InBounds(cell) && (cell.X == 0 || cell.Y == 0 || cell.X == Width - 1 || cell.Y == Height - 1);
        }

        public int ToIndex(GridCoord cell)
        {
            return cell.Y * Width + cell.X;
        }

        public GridCoord FromIndex(int index)
        {
            return new GridCoord(index % Width, index / Width);
        }

        public CellType Get(GridCoord cell)
        {
            if (!InBounds(cell))
            {
                throw new ArgumentOutOfRangeException(nameof(cell), $"Cell {cell} is outside a {Width}x{Height} grid.");
            }

            return _cells[ToIndex(cell)];
        }

        public void Set(GridCoord cell, CellType type)
        {
            if (!InBounds(cell))
            {
                throw new ArgumentOutOfRangeException(nameof(cell), $"Cell {cell} is outside a {Width}x{Height} grid.");
            }

            _cells[ToIndex(cell)] = type;
        }

        public bool IsWalkable(GridCoord cell)
        {
            return InBounds(cell) && IsWalkableType(_cells[ToIndex(cell)]);
        }

        public GridMap Clone()
        {
            var copy = new GridMap(Width, Height);
            Array.Copy(_cells, copy._cells, _cells.Length);
            return copy;
        }
    }
}
