using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Events;
using Game.Core.Mathematics;
using Game.Presentation.Art;
using UnityEngine;

namespace Game.Presentation.Battle
{
    /// <summary>Pooled projectile models that follow the simulated projectiles.</summary>
    public sealed class ProjectileViewPresenter : IDisposable
    {
        private const float MinHeadingSqrMagnitude = 0.000001f;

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
                Place(view.Instance.transform, view.Projectile);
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
            var instance = _pool.Get(projectile.Stats.Level.ProjectileModel, _parent);
            Place(instance.transform, projectile);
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

        /// <summary>Position, and +Z towards the aim point (arrows point where they fly).</summary>
        private void Place(Transform transform, Projectile projectile)
        {
            transform.position = ToWorld(projectile);
            var heading = WorldMapping.ToWorldDirection(projectile.AimPoint - projectile.Position);
            if (heading.sqrMagnitude > MinHeadingSqrMagnitude)
            {
                transform.rotation = Quaternion.LookRotation(heading, Vector3.up);
            }
        }

        private Vector3 ToWorld(Projectile projectile)
        {
            var position = WorldMapping.ToWorld(projectile.Position);
            position.y = _visuals.projectileHeight;
            if (projectile.TargetFlying)
            {
                // Climb towards the flight height as the shot nears its target.
                var travelled = Vec2.Distance(projectile.Origin, projectile.Position);
                var left = Vec2.Distance(projectile.Position, projectile.AimPoint);
                var progress = travelled + left > 0f ? travelled / (travelled + left) : 1f;
                position.y = Mathf.Lerp(_visuals.projectileHeight, _visuals.flyerHeight, progress);
            }

            return position;
        }
    }
}
