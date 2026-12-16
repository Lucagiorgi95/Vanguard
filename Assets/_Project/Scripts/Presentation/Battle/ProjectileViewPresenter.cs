using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Events;
using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>Pooled projectile models that follow the simulated projectiles.</summary>
    public sealed class ProjectileViewPresenter : IDisposable
    {
        private readonly PrefabPool _pool;
        private readonly BattleVisuals _visuals;
        private readonly Transform _parent;
        private readonly Dictionary<int, (Projectile Projectile, GameObject Instance)> _views =
            new Dictionary<int, (Projectile, GameObject)>();
        private readonly IDisposable[] _subscriptions;

        public ProjectileViewPresenter(IEventBus bus, PrefabPool pool, BattleVisuals visuals, Transform parent)
        {
            _pool = pool;
            _visuals = visuals;
            _parent = parent;
            _subscriptions = new[]
            {
                bus.Subscribe<ProjectileFired>(OnFired),
                bus.Subscribe<ProjectileRemoved>(OnRemoved),
            };
        }

        public void Sync()
        {
            foreach (var view in _views.Values)
            {
                view.Instance.transform.position = ToWorld(view.Projectile);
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

        private void OnFired(ProjectileFired e)
        {
            var projectile = e.Projectile;
            var instance = _pool.Get(projectile.Stats.ProjectileModel, _parent);
            instance.transform.position = ToWorld(projectile);
            _views[projectile.Id] = (projectile, instance);
        }

        private void OnRemoved(ProjectileRemoved e)
        {
            if (_views.TryGetValue(e.ProjectileId, out var view))
            {
                _views.Remove(e.ProjectileId);
                _pool.Release(view.Instance);
            }
        }

        private Vector3 ToWorld(Projectile projectile)
        {
            var position = WorldMapping.ToWorld(projectile.Position);
            position.y = _visuals.projectileHeight;
            return position;
        }
    }
}
