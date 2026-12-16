using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Game.Presentation.Art
{
    /// <summary>
    /// One UnityEngine.Pool.ObjectPool per model id. Instances come from the ModelRegistry,
    /// are deactivated (not destroyed) on release and reused by the next Get.
    /// </summary>
    public sealed class PrefabPool : IDisposable
    {
        private const int DefaultCapacity = 16;
        private const int MaxPooledPerModel = 256;

        private readonly ModelRegistry _registry;
        private readonly Transform _root;
        private readonly Dictionary<string, ObjectPool<GameObject>> _pools = new Dictionary<string, ObjectPool<GameObject>>();
        private readonly Dictionary<GameObject, string> _owner = new Dictionary<GameObject, string>();

        public PrefabPool(ModelRegistry registry, Transform root)
        {
            _registry = registry;
            _root = root;
        }

        /// <summary>Active instance of the model, parented to <paramref name="parent"/> (or the pool root).</summary>
        public GameObject Get(string modelId, Transform parent = null)
        {
            var instance = GetPool(modelId).Get();
            instance.transform.SetParent(parent != null ? parent : _root, false);
            return instance;
        }

        public void Release(GameObject instance)
        {
            if (instance == null)
            {
                return;
            }

            if (_owner.TryGetValue(instance, out var modelId))
            {
                _pools[modelId].Release(instance);
            }
            else
            {
                UnityEngine.Object.Destroy(instance);
            }
        }

        public void Dispose()
        {
            foreach (var pool in _pools.Values)
            {
                pool.Clear();
            }

            _pools.Clear();
            _owner.Clear();
        }

        private ObjectPool<GameObject> GetPool(string modelId)
        {
            if (_pools.TryGetValue(modelId, out var pool))
            {
                return pool;
            }

            pool = new ObjectPool<GameObject>(
                createFunc: () =>
                {
                    var instance = _registry.Spawn(modelId, _root);
                    _owner[instance] = modelId;
                    return instance;
                },
                actionOnGet: instance => instance.SetActive(true),
                actionOnRelease: instance =>
                {
                    instance.SetActive(false);
                    instance.transform.SetParent(_root, false);
                },
                actionOnDestroy: instance =>
                {
                    _owner.Remove(instance);
                    if (instance != null)
                    {
                        UnityEngine.Object.Destroy(instance);
                    }
                },
                collectionCheck: Application.isEditor,
                defaultCapacity: DefaultCapacity,
                maxSize: MaxPooledPerModel);
            _pools.Add(modelId, pool);
            return pool;
        }
    }
}
