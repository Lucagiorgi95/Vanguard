using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Paths;
using Game.Presentation.Art;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// The board: one tile model per cell, the spawn and base models on top of the road, and bridge decks.
    /// When a Path card changes the roads (<see cref="RoadsChanged"/>) only the changed cells are rebuilt.
    /// Tiles change rarely (a few times per battle), so they are instantiated and destroyed, not pooled.
    /// </summary>
    public sealed class GridView : IDisposable
    {
        // Extra board size (cells) around the grid, so the outer tiles get a visible rim.
        private const float BoardRim = 0.3f;
        private const float HorizontalDeckYaw = 90f;

        // Obstacles under a bridge are squashed so they fit below the deck.
        private const float ObstacleUnderBridgeScale = 0.5f;

        private readonly GridMap _grid;
        private readonly PathService _paths;
        private readonly TileModelsConfig _tiles;
        private readonly ModelRegistry _registry;
        private readonly Transform _root;
        private readonly Dictionary<GridCoord, List<GameObject>> _cellObjects = new Dictionary<GridCoord, List<GameObject>>();
        private readonly IDisposable _subscription;

        public GridView(GridMap grid, PathService paths, TileModelsConfig tiles, ModelRegistry registry, IEventBus bus, Transform parent)
        {
            _grid = grid;
            _paths = paths;
            _tiles = tiles;
            _registry = registry;
            _root = new GameObject("Grid").transform;
            _root.SetParent(parent, false);

            // The board model is 1x1; stretch it under the whole grid (cell centres go from 0 to size-1).
            var board = registry.Spawn(tiles.Board, _root).transform;
            board.name = "Board";
            board.localPosition = new Vector3((grid.Width - 1) * 0.5f, 0f, (grid.Height - 1) * 0.5f) * WorldMapping.CellSize;
            board.localScale = new Vector3((grid.Width + BoardRim) * WorldMapping.CellSize, 1f, (grid.Height + BoardRim) * WorldMapping.CellSize);

            for (var y = 0; y < grid.Height; y++)
            {
                for (var x = 0; x < grid.Width; x++)
                {
                    BuildCell(new GridCoord(x, y));
                }
            }

            _subscription = bus.Subscribe<RoadsChanged>(OnRoadsChanged);
        }

        public void Dispose()
        {
            _subscription.Dispose();
        }

        private void OnRoadsChanged(RoadsChanged e)
        {
            foreach (var cell in e.Cells)
            {
                if (_cellObjects.TryGetValue(cell, out var objects))
                {
                    foreach (var instance in objects)
                    {
                        if (instance != null)
                        {
                            Object.Destroy(instance);
                        }
                    }

                    _cellObjects.Remove(cell);
                }

                BuildCell(cell);
            }
        }

        private void BuildCell(GridCoord cell)
        {
            var objects = new List<GameObject>();
            _cellObjects[cell] = objects;
            var type = _grid.Get(cell);
            switch (type)
            {
                case CellType.Empty:
                    objects.Add(Place(_tiles.Ground, cell, $"Tile {cell}"));
                    break;
                case CellType.Blocked:
                    objects.Add(Place(_tiles.Blocked, cell, $"Tile {cell}"));
                    break;
                case CellType.Bridge:
                    // The obstacle stays under the bridge.
                    var obstacle = Place(_tiles.Blocked, cell, $"Tile {cell}");
                    obstacle.transform.localScale = new Vector3(1f, ObstacleUnderBridgeScale, 1f);
                    objects.Add(obstacle);
                    objects.Add(PlaceDeck(cell));
                    break;
                case CellType.Crossing:
                    objects.Add(Place(_tiles.Road, cell, $"Tile {cell}"));
                    objects.Add(PlaceDeck(cell));
                    break;
                default:
                    objects.Add(Place(_tiles.Road, cell, $"Tile {cell}"));
                    break;
            }

            if (type == CellType.Spawn)
            {
                objects.Add(Place(_tiles.Spawn, cell, $"Spawn {cell}"));
            }
            else if (type == CellType.Base)
            {
                objects.Add(Place(_tiles.Base, cell, $"Base {cell}"));
            }
        }

        private GameObject PlaceDeck(GridCoord cell)
        {
            var modelId = string.IsNullOrEmpty(_tiles.Bridge) ? _tiles.Road : _tiles.Bridge;
            var deck = Place(modelId, cell, $"Bridge {cell}");
            if (_paths.TryGetBridgeAxis(cell, out var horizontal) && horizontal)
            {
                deck.transform.localRotation = Quaternion.Euler(0f, HorizontalDeckYaw, 0f);
            }

            return deck;
        }

        private GameObject Place(string modelId, GridCoord cell, string objectName)
        {
            var instance = _registry.Spawn(modelId, _root);
            instance.name = objectName;
            instance.transform.localPosition = WorldMapping.ToWorld(cell);
            return instance;
        }
    }
}
