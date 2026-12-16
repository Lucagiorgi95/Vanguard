using System.Collections.Generic;
using System.IO;
using Game.Presentation.Art;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.Setup
{
    /// <summary>
    /// Phase-1 art: builds flat-coloured URP materials and prefabs out of Unity primitives,
    /// and registers them in the ModelRegistry. Re-running it regenerates the placeholder prefabs
    /// but never replaces a registry entry that already points to a prefab (e.g. a Kenney model).
    /// Conventions: 1 unit = 1 cell, pivot on the ground at the cell centre, front facing +Z.
    /// </summary>
    public static class PlaceholderArtSetup
    {
        public const string RegistryPath = "Assets/_Project/Settings/ModelRegistry.asset";

        private const string MaterialsFolder = "Assets/_Project/Materials/Placeholder";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Placeholder";
        private const string LitShaderName = "Universal Render Pipeline/Lit";
        private const string BaseColorProperty = "_BaseColor";
        private const string SmoothnessProperty = "_Smoothness";
        private const float FlatSmoothness = 0.1f;

        // Tables are built on demand instead of being static fields:
        // Unity 6.7 flags static state that is not reset between play sessions (UAL0010).
        private static Dictionary<string, Color> CreatePalette() => new Dictionary<string, Color>
        {
            { "Grass", new Color(0.40f, 0.64f, 0.33f) },
            { "Road", new Color(0.78f, 0.66f, 0.47f) },
            { "Rock", new Color(0.50f, 0.50f, 0.54f) },
            { "Stone", new Color(0.64f, 0.61f, 0.57f) },
            { "Portal", new Color(0.56f, 0.27f, 0.86f) },
            { "BaseWall", new Color(0.26f, 0.46f, 0.80f) },
            { "BaseCrystal", new Color(0.45f, 0.90f, 1.00f) },
            { "EnemyRed", new Color(0.86f, 0.24f, 0.21f) },
            { "Dark", new Color(0.12f, 0.12f, 0.14f) },
            { "Soil", new Color(0.25f, 0.33f, 0.20f) },
        };

        private static ModelSpec[] CreateModels() => new[]
        {
            new ModelSpec("board_base",
                new Part(PrimitiveType.Cube, "Soil", new Vector3(0f, -0.25f, 0f), new Vector3(1f, 0.3f, 1f))),
            new ModelSpec("tile_ground",
                new Part(PrimitiveType.Cube, "Grass", new Vector3(0f, -0.05f, 0f), new Vector3(0.96f, 0.1f, 0.96f))),
            new ModelSpec("tile_road",
                new Part(PrimitiveType.Cube, "Road", new Vector3(0f, -0.07f, 0f), new Vector3(1f, 0.1f, 1f))),
            new ModelSpec("tile_blocked",
                new Part(PrimitiveType.Cube, "Grass", new Vector3(0f, -0.05f, 0f), new Vector3(0.96f, 0.1f, 0.96f)),
                new Part(PrimitiveType.Cube, "Rock", new Vector3(-0.05f, 0.22f, 0.05f), new Vector3(0.55f, 0.45f, 0.5f), new Vector3(0f, 25f, 0f)),
                new Part(PrimitiveType.Cube, "Rock", new Vector3(0.24f, 0.1f, -0.22f), new Vector3(0.25f, 0.2f, 0.25f), new Vector3(0f, -15f, 0f))),
            new ModelSpec("spawn_portal",
                new Part(PrimitiveType.Cylinder, "Portal", new Vector3(0f, 0.01f, 0f), new Vector3(0.85f, 0.02f, 0.85f)),
                new Part(PrimitiveType.Cube, "Stone", new Vector3(-0.4f, 0.4f, 0f), new Vector3(0.12f, 0.8f, 0.12f)),
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0.4f, 0.4f, 0f), new Vector3(0.12f, 0.8f, 0.12f)),
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.84f, 0f), new Vector3(0.96f, 0.1f, 0.16f))),
            new ModelSpec("base_core",
                new Part(PrimitiveType.Cube, "BaseWall", new Vector3(0f, 0.3f, 0f), new Vector3(0.8f, 0.6f, 0.8f)),
                new Part(PrimitiveType.Cylinder, "BaseCrystal", new Vector3(0f, 0.75f, 0f), new Vector3(0.35f, 0.15f, 0.35f)),
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0.3f, 0.9f, 0.3f), new Vector3(0.04f, 0.6f, 0.04f))),
            new ModelSpec("enemy_raider",
                new Part(PrimitiveType.Capsule, "EnemyRed", new Vector3(0f, 0.3f, 0f), new Vector3(0.3f, 0.3f, 0.3f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(0f, 0.42f, 0.13f), new Vector3(0.18f, 0.08f, 0.06f))),
        };

        [MenuItem("Tools/Setup/Placeholder Art (M1)", priority = 1)]
        public static void Run()
        {
            SetupUtility.EnsureFolder(MaterialsFolder);
            SetupUtility.EnsureFolder(PrefabsFolder);

            var materials = CreateMaterials();
            var registry = LoadOrCreateRegistry();
            var models = CreateModels();
            var added = 0;
            foreach (var spec in models)
            {
                var prefab = CreatePrefab(spec, materials);
                if (registry.EditorAddIfMissing(spec.Id, prefab))
                {
                    added++;
                }
            }

            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Setup] Placeholder art: {models.Length} prefabs generated, {added} registry entries added.");
        }

        private static Dictionary<string, Material> CreateMaterials()
        {
            var shader = Shader.Find(LitShaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"Shader '{LitShaderName}' not found: is URP installed?");
            }

            var materials = new Dictionary<string, Material>();
            foreach (var pair in CreatePalette())
            {
                var path = $"{MaterialsFolder}/M_{pair.Key}.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }

                material.SetColor(BaseColorProperty, pair.Value);
                material.SetFloat(SmoothnessProperty, FlatSmoothness);
                EditorUtility.SetDirty(material);
                materials.Add(pair.Key, material);
            }

            return materials;
        }

        private static GameObject CreatePrefab(ModelSpec spec, Dictionary<string, Material> materials)
        {
            var root = new GameObject(spec.Id);
            try
            {
                for (var i = 0; i < spec.Parts.Length; i++)
                {
                    var part = spec.Parts[i];
                    var piece = GameObject.CreatePrimitive(part.Shape);
                    Object.DestroyImmediate(piece.GetComponent<Collider>()); // Picking uses grid math, not physics.
                    piece.name = $"{part.Material}_{i}";
                    piece.transform.SetParent(root.transform, false);
                    piece.transform.localPosition = part.Position;
                    piece.transform.localRotation = Quaternion.Euler(part.Euler);
                    piece.transform.localScale = part.Scale;
                    piece.GetComponent<MeshRenderer>().sharedMaterial = materials[part.Material];
                }

                var path = $"{PrefabsFolder}/{spec.Id}.prefab";
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static ModelRegistry LoadOrCreateRegistry()
        {
            var registry = AssetDatabase.LoadAssetAtPath<ModelRegistry>(RegistryPath);
            if (registry != null)
            {
                return registry;
            }

            SetupUtility.EnsureFolder(Path.GetDirectoryName(RegistryPath)?.Replace('\\', '/'));
            registry = ScriptableObject.CreateInstance<ModelRegistry>();
            AssetDatabase.CreateAsset(registry, RegistryPath);
            return registry;
        }

        private readonly struct ModelSpec
        {
            public readonly string Id;
            public readonly Part[] Parts;

            public ModelSpec(string id, params Part[] parts)
            {
                Id = id;
                Parts = parts;
            }
        }

        private readonly struct Part
        {
            public readonly PrimitiveType Shape;
            public readonly string Material;
            public readonly Vector3 Position;
            public readonly Vector3 Scale;
            public readonly Vector3 Euler;

            public Part(PrimitiveType shape, string material, Vector3 position, Vector3 scale, Vector3 euler = default)
            {
                Shape = shape;
                Material = material;
                Position = position;
                Scale = scale;
                Euler = euler;
            }
        }
    }
}
