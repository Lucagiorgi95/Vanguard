using Game.Core.Grid;
using Game.Core.Mathematics;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>Converts Game.Core grid units to Unity world space (core X -> world X, core Y -> world Z).</summary>
    public static class WorldMapping
    {
        /// <summary>World size of a cell. Placeholder and final prefabs are modelled on 1-unit cells.</summary>
        public const float CellSize = 1f;

        public static Vector3 ToWorld(GridCoord cell)
        {
            return new Vector3(cell.X * CellSize, 0f, cell.Y * CellSize);
        }

        public static Vector3 ToWorld(Vec2 position)
        {
            return new Vector3(position.X * CellSize, 0f, position.Y * CellSize);
        }

        public static Vector3 ToWorldDirection(Vec2 direction)
        {
            return new Vector3(direction.X, 0f, direction.Y);
        }
    }
}
