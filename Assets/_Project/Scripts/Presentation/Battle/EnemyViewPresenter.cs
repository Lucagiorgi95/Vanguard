using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Events;
using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// One pooled model per live enemy: taken on EnemySpawned, returned on EnemyRemoved,
    /// moved every frame from the simulation state; flashes and updates its health bar when hit.
    /// </summary>
    public sealed class EnemyViewPresenter : IDisposable
    {
        // Ignore near-zero headings so a model never snaps to a default rotation.
        private const float MinHeadingSqrMagnitude = 0.0001f;

        private readonly EnemyService _enemies;
        private readonly PrefabPool _pool;
        private readonly BattleVisuals _visuals;
        private readonly Camera _camera;
        private readonly Transform _parent;
        private readonly Dictionary<int, EnemyView> _views = new Dictionary<int, EnemyView>();
        private readonly List<int> _staleIds = new List<int>();
        private readonly IDisposable[] _subscriptions;

        public EnemyViewPresenter(EnemyService enemies, IEventBus bus, PrefabPool pool, BattleVisuals visuals, Camera viewCamera, Transform parent)
        {
            _enemies = enemies;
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
                view.position = WorldMapping.ToWorld(enemy.Position);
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
            instance.transform.position = WorldMapping.ToWorld(enemy.Position);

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
