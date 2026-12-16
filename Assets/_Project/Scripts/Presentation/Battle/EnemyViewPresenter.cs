using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Events;
using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// Keeps one model per live enemy: created on EnemySpawned, released on EnemyRemoved,
    /// moved every frame from the simulation state. (Instantiate/Destroy for now; pooled from M2.)
    /// </summary>
    public sealed class EnemyViewPresenter : IDisposable
    {
        // Ignore near-zero headings so a model never snaps to a default rotation.
        private const float MinHeadingSqrMagnitude = 0.0001f;

        private readonly EnemyService _enemies;
        private readonly ModelRegistry _registry;
        private readonly Transform _parent;
        private readonly Dictionary<int, Transform> _views = new Dictionary<int, Transform>();
        private readonly List<int> _staleIds = new List<int>();
        private readonly IDisposable _spawnedSubscription;
        private readonly IDisposable _removedSubscription;

        public EnemyViewPresenter(EnemyService enemies, IEventBus bus, ModelRegistry registry, Transform parent)
        {
            _enemies = enemies;
            _registry = registry;
            _parent = parent;
            _spawnedSubscription = bus.Subscribe<EnemySpawned>(OnEnemySpawned);
            _removedSubscription = bus.Subscribe<EnemyRemoved>(OnEnemyRemoved);
        }

        public int Count => _views.Count;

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

                var view = pair.Value;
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
            _spawnedSubscription.Dispose();
            _removedSubscription.Dispose();
            foreach (var view in _views.Values)
            {
                if (view != null)
                {
                    UnityEngine.Object.Destroy(view.gameObject);
                }
            }

            _views.Clear();
        }

        private void OnEnemySpawned(EnemySpawned e)
        {
            if (!_enemies.TryGet(e.EnemyId, out var enemy))
            {
                return;
            }

            var view = _registry.Spawn(enemy.Definition.Model, _parent).transform;
            view.name = $"Enemy {enemy.Id} ({enemy.Definition.Id})";
            _views.Add(enemy.Id, view);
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
                if (view != null)
                {
                    UnityEngine.Object.Destroy(view.gameObject);
                }
            }
        }
    }
}
