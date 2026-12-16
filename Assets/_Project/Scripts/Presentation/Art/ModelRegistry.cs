using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// Maps model IDs used in the JSON data (e.g. "tower_cannon_lv1") to prefabs.
    /// Swapping placeholder art for final art only changes entries here, never game logic.
    /// Every prefab is modelled on a 1x1 cell, pivot at ground level, facing +Z.
    /// </summary>
    [CreateAssetMenu(fileName = "ModelRegistry", menuName = "Vanguard/Model Registry")]
    public sealed class ModelRegistry : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string id;
            public GameObject prefab;
        }

        [SerializeField]
        private List<Entry> entries = new List<Entry>();

        private Dictionary<string, GameObject> _lookup;
        private HashSet<string> _reportedMissing;

        public IReadOnlyList<Entry> Entries => entries;

        public bool TryGetPrefab(string id, out GameObject prefab)
        {
            EnsureLookup();
            return _lookup.TryGetValue(id ?? string.Empty, out prefab) && prefab != null;
        }

        /// <summary>
        /// Instantiates the model. A missing ID gives a magenta cube and a single warning,
        /// so a forgotten entry is obvious but never blocks the game.
        /// </summary>
        public GameObject Spawn(string id, Transform parent)
        {
            if (TryGetPrefab(id, out var prefab))
            {
                return Instantiate(prefab, parent);
            }

            _reportedMissing ??= new HashSet<string>();
            if (_reportedMissing.Add(id ?? string.Empty))
            {
                Debug.LogWarning($"[ModelRegistry] No prefab for model id '{id}': using a placeholder cube.");
            }

            var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(fallback.GetComponent<Collider>());
            fallback.name = $"MISSING_{id}";
            fallback.transform.SetParent(parent, false);
            fallback.GetComponent<Renderer>().material.color = Color.magenta;
            return fallback;
        }

#if UNITY_EDITOR
        /// <summary>Editor setup only: adds an entry or fills an empty one. Never replaces an assigned prefab.</summary>
        public bool EditorAddIfMissing(string id, GameObject prefab)
        {
            for (var i = 0; i < entries.Count; i++)
            {
                if (entries[i].id != id)
                {
                    continue;
                }

                if (entries[i].prefab != null)
                {
                    return false;
                }

                entries[i] = new Entry { id = id, prefab = prefab };
                _lookup = null;
                return true;
            }

            entries.Add(new Entry { id = id, prefab = prefab });
            _lookup = null;
            return true;
        }
#endif

        private void OnEnable()
        {
            _lookup = null;
            _reportedMissing = null;
        }

        private void OnValidate()
        {
            _lookup = null;
        }

        private void EnsureLookup()
        {
            if (_lookup != null)
            {
                return;
            }

            _lookup = new Dictionary<string, GameObject>();
            foreach (var entry in entries)
            {
                if (string.IsNullOrEmpty(entry.id))
                {
                    continue;
                }

                if (_lookup.ContainsKey(entry.id))
                {
                    Debug.LogWarning($"[ModelRegistry] Duplicate model id '{entry.id}' in {name}: the first entry wins.");
                    continue;
                }

                _lookup.Add(entry.id, entry.prefab);
            }
        }
    }
}
