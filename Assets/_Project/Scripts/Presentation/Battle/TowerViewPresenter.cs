using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Events;
using Game.Core.Towers;
using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// Tower models. A child named "Turret" (if the model has one) turns towards the current target.
    /// </summary>
    public sealed class TowerViewPresenter : IDisposable
    {
        private const string TurretChildName = "Turret";

        // Ignore near-zero aim vectors (target right on top of the tower).
        private const float MinAimSqrMagnitude = 0.0001f;

        private readonly PrefabPool _pool;
        private readonly EnemyService _enemies;
        private readonly BattleVisuals _visuals;
        private readonly Transform _parent;
        private readonly Dictionary<int, View> _views = new Dictionary<int, View>();
        private readonly IDisposable[] _subscriptions;

        public TowerViewPresenter(IEventBus bus, PrefabPool pool, EnemyService enemies, BattleVisuals visuals, Transform parent)
        {
            _pool = pool;
            _enemies = enemies;
            _visuals = visuals;
            _parent = parent;
            _subscriptions = new[]
            {
                bus.Subscribe<TowerPlaced>(e => Show(e.Tower)),
                bus.Subscribe<TowerRemoved>(e => Hide(e.Tower.Id)),
                bus.Subscribe<TowerLevelChanged>(e => OnLevelChanged(e.Tower)),
            };
        }

        public void Sync(float deltaTime)
        {
            foreach (var view in _views.Values)
            {
                if (view.Turret == null || view.Tower.CurrentTargetId < 0)
                {
                    continue;
                }

                if (!_enemies.TryGet(view.Tower.CurrentTargetId, out var target))
                {
                    continue;
                }

                var aim = WorldMapping.ToWorld(target.Position) - view.Turret.position;
                aim.y = 0f;
                if (aim.sqrMagnitude < MinAimSqrMagnitude)
                {
                    continue;
                }

                var desired = Quaternion.LookRotation(aim, Vector3.up);
                view.Turret.rotation = Quaternion.RotateTowards(view.Turret.rotation, desired, _visuals.turretTurnSpeed * deltaTime);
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

        private void Show(Tower tower)
        {
            var instance = _pool.Get(tower.LevelData.Model, _parent);
            instance.name = $"Tower {tower.Id} ({tower.Definition.Id} lv{tower.Level})";
            instance.transform.localPosition = WorldMapping.ToWorld(tower.Cell);
            instance.transform.localRotation = Quaternion.identity;
            var turret = instance.transform.Find(TurretChildName);
            if (turret != null)
            {
                turret.localRotation = Quaternion.identity;
            }

            _views[tower.Id] = new View(tower, instance, turret);
        }

        /// <summary>Every level has its own model: swap it, keeping the turret aim.</summary>
        private void OnLevelChanged(Tower tower)
        {
            if (!_views.TryGetValue(tower.Id, out var old))
            {
                return;
            }

            var aim = old.Turret != null ? old.Turret.rotation : Quaternion.identity;
            Hide(tower.Id);
            Show(tower);
            var turret = _views[tower.Id].Turret;
            if (turret != null)
            {
                turret.rotation = aim;
            }
        }

        private void Hide(int towerId)
        {
            if (_views.TryGetValue(towerId, out var view))
            {
                _views.Remove(towerId);
                _pool.Release(view.Instance);
            }
        }

        private sealed class View
        {
            public View(Tower tower, GameObject instance, Transform turret)
            {
                Tower = tower;
                Instance = instance;
                Turret = turret;
            }

            public Tower Tower { get; }

            public GameObject Instance { get; }

            public Transform Turret { get; }
        }
    }
}
