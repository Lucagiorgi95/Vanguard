using Game.Core.Data;
using Game.Core.Grid;
using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>Instantiates one tile model per cell, plus the spawn and base models on top of the road.</summary>
    public static class GridViewBuilder
    {
        // Extra board size (cells) around the grid, so the outer tiles get a visible rim.
        private const float BoardRim = 0.3f;

        public static Transform Build(GridMap grid, TileModelsConfig tiles, ModelRegistry registry, Transform parent)
        {
            var root = new GameObject("Grid").transform;
            root.SetParent(parent, false);

            // The board model is 1x1; stretch it under the whole grid (cell centres go from 0 to size-1).
            var board = registry.Spawn(tiles.Board, root).transform;
            board.name = "Board";
            board.localPosition = new Vector3((grid.Width - 1) * 0.5f, 0f, (grid.Height - 1) * 0.5f) * WorldMapping.CellSize;
            board.localScale = new Vector3((grid.Width + BoardRim) * WorldMapping.CellSize, 1f, (grid.Height + BoardRim) * WorldMapping.CellSize);

            for (var y = 0; y < grid.Height; y++)
            {
                for (var x = 0; x < grid.Width; x++)
                {
                    var cell = new GridCoord(x, y);
                    var type = grid.Get(cell);
                    var tileId = GridMap.IsWalkableType(type) ? tiles.Road : type == CellType.Blocked ? tiles.Blocked : tiles.Ground;
                    Place(registry, tileId, cell, root, $"Tile {cell}");

                    if (type == CellType.Spawn)
                    {
                        Place(registry, tiles.Spawn, cell, root, $"Spawn {cell}");
                    }
                    else if (type == CellType.Base)
                    {
                        Place(registry, tiles.Base, cell, root, $"Base {cell}");
                    }
                }
            }

            return root;
        }

        private static void Place(ModelRegistry registry, string modelId, GridCoord cell, Transform parent, string objectName)
        {
            var instance = registry.Spawn(modelId, parent);
            instance.name = objectName;
            instance.transform.localPosition = WorldMapping.ToWorld(cell);
        }
    }
}
