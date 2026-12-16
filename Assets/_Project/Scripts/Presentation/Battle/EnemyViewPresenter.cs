using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Paths;
using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// One pooled model per live enemy: taken on EnemySpawned, returned on EnemyRemoved,
    /// moved every frame from the simulation state; flashes and updates its health bar when hit.
    /// Flying enemies are drawn at flight height with their shadow on the ground; ground enemies climb onto
    /// bridge decks (and stay under a crossing when they walk along the road beneath it).
    /// </summary>
    public sealed class EnemyViewPresenter : IDisposable
    {
        // Ignore near-zero headings so a model never snaps to a default rotation.
        private const float MinHeadingSqrMagnitude = 0.0001f;

        // Flyer shadows sit just above the ground tiles (whose top is at y = 0).
        private const float ShadowHeight = 0.01f;

        private readonly EnemyService _enemies;
        private readonly GridMap _grid;
        private readonly PathService _paths;
        private readonly PrefabPool _pool;
        private readonly BattleVisuals _visuals;
        private readonly Camera _camera;
        private readonly Transform _parent;
        private readonly Dictionary<int, EnemyView> _views = new Dictionary<int, EnemyView>();
        private readonly List<int> _staleIds = new List<int>();
        private readonly IDisposable[] _subscriptions;

        public EnemyViewPresenter(EnemyService enemies, GridMap grid, PathService paths, IEventBus bus, PrefabPool pool, BattleVisuals visuals, Camera viewCamera, Transform parent)
        {
            _enemies = enemies;
            _grid = grid;
            _paths = paths;
            _pool = pool;
            _visuals = visuals;
            _camera = viewCamera;
            _parent = parent;
            _subscriptions = new[]
            {
                bus.Subscribe<EnemySpawned>(OnEnemySpawned),
                bus.Subscribe<EnemyRemoved>(OnEnemyRemoved),
                bus.Subscribe<EnemyDamaged>(OnEnemyDamaged),
            };
        }

        public int Count => _views.Count;

        /// <summary>World position of an enemy's model, for effects that follow it.</summary>
        public bool TryGetView(int enemyId, out EnemyView view)
        {
            return _views.TryGetValue(enemyId, out view);
        }

        /// <summary>Copies simulation positions to the models. Call once per frame after the simulation tick.</summary>
        public void Sync()
        {
            _staleIds.Clear();
            foreach (var pair in _views)
            {
                if (!_enemies.TryGet(pair.Key, out var enemy))
                {
                    _staleIds.Add(pair.Key);
                    continue;
                }

                var view = pair.Value.transform;
                var position = WorldMapping.ToWorld(enemy.Position);
                position.y = enemy.IsFlying
                    ? _visuals.flyerHeight
                    : Mathf.MoveTowards(view.position.y, GroundHeight(enemy), _visuals.bridgeClimbSpeed * Time.deltaTime);
                view.position = position;
                var shadow = pair.Value.Shadow;
                if (shadow != null)
                {
                    shadow.position = new Vector3(position.x, ShadowHeight, position.z);
                }

                var heading = WorldMapping.ToWorldDirection(enemy.Direction);
                if (heading.sqrMagnitude > MinHeadingSqrMagnitude)
                {
                    view.rotation = Quaternion.LookRotation(heading, Vector3.up);
                }
            }

            // Safety net: should never happen, since every removal publishes EnemyRemoved.
            foreach (var id in _staleIds)
            {
                Release(id);
            }
        }

        /// <summary>Deck height on bridges and on crossings walked along the bridge; 0 elsewhere.</summary>
        private float GroundHeight(Enemy enemy)
        {
            var cell = new GridCoord(Mathf.RoundToInt(enemy.Position.X), Mathf.RoundToInt(enemy.Position.Y));
            if (!_grid.InBounds(cell))
            {
                return 0f;
            }

            var type = _grid.Get(cell);
            if (type == CellType.Bridge)
            {
                return _visuals.bridgeDeckHeight;
            }

            if (type == CellType.Crossing && _paths.TryGetBridgeAxis(cell, out var horizontal))
            {
                var walksHorizontally = Mathf.Abs(enemy.Direction.X) > Mathf.Abs(enemy.Direction.Y);
                return walksHorizontally == horizontal ? _visuals.bridgeDeckHeight : 0f;
            }

            return 0f;
        }

        public void Dispose()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }

            // Models are not released: Dispose runs at scene teardown, when Unity destroys them anyway.
            _views.Clear();
        }

        private void OnEnemySpawned(EnemySpawned e)
        {
            if (!_enemies.TryGet(e.EnemyId, out var enemy))
            {
                return;
            }

            var instance = _pool.Get(enemy.Definition.Model, _parent);
            instance.name = $"Enemy {enemy.Id} ({enemy.Definition.Id})";
            var spawnPosition = WorldMapping.ToWorld(enemy.Position);
            spawnPosition.y = enemy.IsFlying ? _visuals.flyerHeight : 0f;
            instance.transform.position = spawnPosition;

            var view = instance.GetComponent<EnemyView>();
            if (view == null)
            {
                view = instance.AddComponent<EnemyView>();
            }

            view.Initialize(_visuals, _camera);
            view.ResetState();
            _views.Add(enemy.Id, view);
        }

        private void OnEnemyDamaged(EnemyDamaged e)
        {
            if (!_views.TryGetValue(e.EnemyId, out var view) || !_enemies.TryGet(e.EnemyId, out var enemy))
            {
                return;
            }

            view.SetHealth(enemy.HpFraction);
            if (!e.IsDamageOverTime)
            {
                view.Flash();
            }
        }

        private void OnEnemyRemoved(EnemyRemoved e)
        {
            Release(e.EnemyId);
        }

        private void Release(int id)
        {
            if (_views.TryGetValue(id, out var view))
            {
                _views.Remove(id);
                _pool.Release(view.gameObject);
            }
        }
    }
}
