using System;
using Game.Core.Battle;
using Game.Core.Cards;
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
    /// Card placement (a Structure card waits for a cell): a ghost follows the pointer with a green/red marker
    /// and the range; left click plays the card (new tower, or +1 level on a tower of the same type),
    /// right click / Esc puts it in the reserve. The simulation waits meanwhile (D13).
    /// Otherwise: click a tower to select it; drag a tower onto an identical one to merge them;
    /// click elsewhere or right click / Esc clears the selection. Clicks over the UI are ignored.
    /// </summary>
    public sealed class PlacementController : IDisposable
    {
        private readonly BattleSession _session;
        private readonly IEventBus _bus;
        private readonly GameInputActions _input;
        private readonly Camera _camera;
        private readonly PrefabPool _pool;
        private readonly BattleVisuals _visuals;
        private readonly RangeIndicator _range;
        private readonly Transform _marker;
        private readonly MeshRenderer _markerRenderer;
        private readonly IDisposable _subscription;

        private CardDefinition _card;
        private GameObject _ghost;
        private Tower _selected;
        private Tower _dragSource;
        private GridCoord _pressCell;
        private bool _dragging;

        public PlacementController(
            BattleSession session,
            IEventBus bus,
            GameInputActions input,
            Camera viewCamera,
            PrefabPool pool,
            BattleVisuals visuals,
            Transform parent)
        {
            _session = session;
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

            _subscription = bus.Subscribe<CardPlacementChanged>(e => OnCardPlacementChanged(e.Card));
        }

        public bool IsPlacing => _card != null;

        public Tower Selected => _selected;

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

        public void SelectTower(Tower tower)
        {
            _selected = tower;
            _range.Show(WorldMapping.ToWorld(tower.Cell), tower.Stats.Range);
            _bus.Publish(new TowerSelected { Tower = tower });
        }

        /// <summary>Call every frame, after the input actions have updated.</summary>
        public void Tick()
        {
            if (_session.IsOver)
            {
                HideOverlays();
                return;
            }

            if (_card != null)
            {
                TickPlacing();
            }
            else if (!_session.Cards.HasOffer)
            {
                TickSelection();
            }
        }

        public void Dispose()
        {
            _subscription.Dispose();
        }

        private void OnCardPlacementChanged(CardDefinition card)
        {
            if (_ghost != null)
            {
                _pool.Release(_ghost);
                _ghost = null;
            }

            _card = card;
            HideOverlays();
            if (card == null)
            {
                return;
            }

            ClearSelection();
            CancelDrag();
            _ghost = _pool.Get(TowerOf(card).Levels[0].Model);
            _ghost.name = "PlacementGhost";
            _ghost.SetActive(false);
        }

        private TowerDefinition TowerOf(CardDefinition card)
        {
            return _session.Data.Towers[card.Tower];
        }

        private void TickPlacing()
        {
            if (_input.Cancel.WasPressedThisFrame())
            {
                _session.Cards.StashPlacingCard(); // Refused when the reserve is full: the card stays.
                return;
            }

            if (!TryGetPointerCell(out var cell) || !_session.Grid.InBounds(cell))
            {
                HideOverlays();
                return;
            }

            var world = WorldMapping.ToWorld(cell);
            var result = _session.Cards.CheckPlay(cell);
            _ghost.SetActive(result == CardPlayResult.Placed);
            _ghost.transform.position = world;
            ShowMarker(world, result != CardPlayResult.Invalid);

            var definition = TowerOf(_card);
            if (result == CardPlayResult.Upgraded && _session.Build.TryGetTowerAt(cell, out var existing))
            {
                // Preview of the range the tower will have one level up.
                _range.Show(world, _session.Upgrades.GetStats(definition, existing.Level + 1).Range);
            }
            else
            {
                _range.Show(world, _session.Upgrades.GetStats(definition, 1).Range);
            }

            if (result != CardPlayResult.Invalid && _input.Confirm.WasPressedThisFrame() && !IsPointerOverUi())
            {
                _session.Cards.Play(cell);
                if (_session.Build.TryGetTowerAt(cell, out var played) && _card == null && !_session.Cards.HasOffer)
                {
                    SelectTower(played);
                }
            }
        }

        private void TickSelection()
        {
            if (_selected != null && !_session.Build.TryGetTowerAt(_selected.Cell, out _))
            {
                ClearSelection(); // Merged away or removed.
            }

            if (_input.Cancel.WasPressedThisFrame())
            {
                CancelDrag();
                ClearSelection();
                return;
            }

            if (_input.Confirm.WasPressedThisFrame() && !IsPointerOverUi())
            {
                if (TryGetPointerCell(out var cell) && _session.Build.TryGetTowerAt(cell, out var tower))
                {
                    _dragSource = tower;
                    _pressCell = cell;
                    _dragging = false;
                }
                else
                {
                    ClearSelection();
                }
            }

            if (_dragSource == null)
            {
                return;
            }

            var hasCell = TryGetPointerCell(out var pointerCell);
            if (!_dragging && hasCell && !pointerCell.Equals(_pressCell))
            {
                _dragging = true;
            }

            Tower target = null;
            if (_dragging && hasCell)
            {
                _session.Build.TryGetTowerAt(pointerCell, out target);
                ShowMarker(WorldMapping.ToWorld(pointerCell), MergeService.CanMerge(_dragSource, target));
            }

            if (!_input.Confirm.WasReleasedThisFrame())
            {
                return;
            }

            var source = _dragSource;
            var wasDragging = _dragging;
            CancelDrag();
            if (!wasDragging)
            {
                SelectTower(source);
            }
            else if (MergeService.CanMerge(source, target))
            {
                _session.Merge.Merge(source, target);
                SelectTower(target);
            }
        }

        private void CancelDrag()
        {
            _dragSource = null;
            _dragging = false;
            _marker.gameObject.SetActive(false);
        }

        private void ShowMarker(Vector3 world, bool valid)
        {
            _marker.gameObject.SetActive(true);
            _marker.position = world + Vector3.up * _visuals.placementMarkerHeight;
            _markerRenderer.sharedMaterial = valid ? _visuals.placementValid : _visuals.placementInvalid;
        }

        private void HideOverlays()
        {
            if (_ghost != null)
            {
                _ghost.SetActive(false);
            }

            _marker.gameObject.SetActive(false);
            if (_selected == null)
            {
                _range.Hide();
            }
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
