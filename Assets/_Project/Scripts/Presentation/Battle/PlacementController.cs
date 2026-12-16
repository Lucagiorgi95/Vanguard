using System;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Towers;
using Game.Presentation.Art;
using Game.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// Mouse interaction with the board.
    /// Placing: a ghost of the tower follows the pointer over the grid with a green/red cell marker and
    /// its range; left click places it, right click / Esc cancels. The simulation is paused meanwhile (D13).
    /// Otherwise: left click on a tower selects it (range shown, info panel opens), click elsewhere or
    /// right click / Esc clears the selection. Clicks over the UI are ignored.
    /// </summary>
    public sealed class PlacementController : IDisposable
    {
        private readonly BuildService _build;
        private readonly GridMap _grid;
        private readonly IEventBus _bus;
        private readonly GameInputActions _input;
        private readonly Camera _camera;
        private readonly PrefabPool _pool;
        private readonly BattleVisuals _visuals;
        private readonly RangeIndicator _range;
        private readonly Transform _marker;
        private readonly MeshRenderer _markerRenderer;

        private TowerDefinition _placing;
        private GameObject _ghost;
        private Tower _selected;

        public PlacementController(
            BuildService build,
            GridMap grid,
            IEventBus bus,
            GameInputActions input,
            Camera viewCamera,
            PrefabPool pool,
            BattleVisuals visuals,
            Transform parent)
        {
            _build = build;
            _grid = grid;
            _bus = bus;
            _input = input;
            _camera = viewCamera;
            _pool = pool;
            _visuals = visuals;
            _range = new RangeIndicator(visuals, parent);

            var marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.Destroy(marker.GetComponent<Collider>());
            marker.name = "PlacementMarker";
            marker.transform.SetParent(parent, false);
            marker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            marker.transform.localScale = Vector3.one * WorldMapping.CellSize;
            _marker = marker.transform;
            _markerRenderer = marker.GetComponent<MeshRenderer>();
            _markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marker.SetActive(false);
        }

        public bool IsPlacing => _placing != null;

        public Tower Selected => _selected;

        public void BeginPlacement(TowerDefinition tower)
        {
            CancelPlacement();
            ClearSelection();
            _placing = tower;
            _ghost = _pool.Get(tower.Levels[0].Model);
            _ghost.name = "PlacementGhost";
            _bus.Publish(new PlacementModeChanged { Active = true });
        }

        public void CancelPlacement()
        {
            if (_placing == null)
            {
                return;
            }

            _placing = null;
            _pool.Release(_ghost);
            _ghost = null;
            _marker.gameObject.SetActive(false);
            _range.Hide();
            _bus.Publish(new PlacementModeChanged { Active = false });
        }

        public void ClearSelection()
        {
            if (_selected == null)
            {
                return;
            }

            _selected = null;
            _range.Hide();
            _bus.Publish(new TowerSelectionCleared());
        }

        /// <summary>Call every frame, after the input actions have updated.</summary>
        public void Tick()
        {
            if (_placing != null)
            {
                TickPlacing();
            }
            else
            {
                TickSelection();
            }
        }

        public void Dispose()
        {
            CancelPlacement();
        }

        private void TickPlacing()
        {
            if (_input.Cancel.WasPressedThisFrame())
            {
                CancelPlacement();
                return;
            }

            if (!TryGetPointerCell(out var cell) || !_grid.InBounds(cell))
            {
                _ghost.SetActive(false);
                _marker.gameObject.SetActive(false);
                _range.Hide();
                return;
            }

            var world = WorldMapping.ToWorld(cell);
            var valid = _build.CanPlace(cell) == PlacementResult.Ok;
            _ghost.SetActive(valid);
            _ghost.transform.position = world;
            _marker.gameObject.SetActive(true);
            _marker.position = world + Vector3.up * _visuals.placementMarkerHeight;
            _markerRenderer.sharedMaterial = valid ? _visuals.placementValid : _visuals.placementInvalid;
            _range.Show(world, _placing.Levels[0].Range);

            if (valid && _input.Confirm.WasPressedThisFrame() && !IsPointerOverUi())
            {
                var definition = _placing;
                CancelPlacement();
                SelectTower(_build.Place(definition.Id, 1, cell));
            }
        }

        private void TickSelection()
        {
            if (_selected != null && !_build.TryGetTowerAt(_selected.Cell, out _))
            {
                ClearSelection(); // Removed by something else.
            }

            if (_input.Cancel.WasPressedThisFrame())
            {
                ClearSelection();
                return;
            }

            if (!_input.Confirm.WasPressedThisFrame() || IsPointerOverUi())
            {
                return;
            }

            if (TryGetPointerCell(out var cell) && _build.TryGetTowerAt(cell, out var tower))
            {
                SelectTower(tower);
            }
            else
            {
                ClearSelection();
            }
        }

        public void SelectTower(Tower tower)
        {
            _selected = tower;
            _range.Show(WorldMapping.ToWorld(tower.Cell), tower.Stats.Range);
            _bus.Publish(new TowerSelected { Tower = tower });
        }

        private bool TryGetPointerCell(out GridCoord cell)
        {
            cell = default;
            var ray = _camera.ScreenPointToRay(_input.PointerPosition.ReadValue<Vector2>());
            var ground = new Plane(Vector3.up, Vector3.zero);
            if (!ground.Raycast(ray, out var distance))
            {
                return false;
            }

            var hit = ray.GetPoint(distance);
            cell = new GridCoord(Mathf.RoundToInt(hit.x / WorldMapping.CellSize), Mathf.RoundToInt(hit.z / WorldMapping.CellSize));
            return true;
        }

        private static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
