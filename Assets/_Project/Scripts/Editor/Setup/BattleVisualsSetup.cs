using Game.Presentation.Art;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.EditorTools.Setup
{
    /// <summary>
    /// Battle overlays and effects: unlit materials (health bars, range ring, placement marker),
    /// particle prefabs (impact, death) and the BattleVisuals asset that references them.
    /// Re-running updates materials and prefabs; tuning values already edited on the asset are kept.
    /// </summary>
    public static class BattleVisualsSetup
    {
        public const string VisualsPath = "Assets/_Project/Settings/BattleVisuals.asset";

        private const string MaterialsFolder = "Assets/_Project/Materials/Overlay";
        private const string VfxFolder = "Assets/_Project/Prefabs/Vfx";
        private const string UnlitShaderName = "Universal Render Pipeline/Unlit";
        private const string ParticleShaderName = "Universal Render Pipeline/Particles/Unlit";
        private const string BaseColorProperty = "_BaseColor";

        private static readonly Color HealthBack = new Color(0.08f, 0.08f, 0.1f);
        private static readonly Color HealthFill = new Color(0.35f, 0.9f, 0.3f);
        private static readonly Color RangeLine = new Color(1f, 0.95f, 0.6f);
        private static readonly Color ChainLine = new Color(0.65f, 0.9f, 1f);
        private static readonly Color PlacementValid = new Color(0.3f, 1f, 0.4f, 0.45f);
        private static readonly Color PlacementInvalid = new Color(1f, 0.25f, 0.2f, 0.45f);
        private static readonly Color PlacementRemoved = new Color(1f, 0.7f, 0.15f, 0.5f);

        private static readonly Color ImpactStart = new Color(1f, 0.75f, 0.3f);
        private static readonly Color ImpactEnd = new Color(0.45f, 0.42f, 0.4f);
        private static readonly Color DeathStart = new Color(0.9f, 0.25f, 0.2f);
        private static readonly Color DeathEnd = new Color(0.2f, 0.15f, 0.15f);

        [MenuItem("Tools/Setup/Battle Visuals", priority = 2)]
        public static void Run()
        {
            SetupUtility.EnsureFolder(MaterialsFolder);
            SetupUtility.EnsureFolder(VfxFolder);

            var visuals = AssetDatabase.LoadAssetAtPath<BattleVisuals>(VisualsPath);
            if (visuals == null)
            {
                visuals = ScriptableObject.CreateInstance<BattleVisuals>();
                AssetDatabase.CreateAsset(visuals, VisualsPath);
            }

            visuals.healthBarBack = UnlitMaterial("M_HealthBack", HealthBack, false);
            visuals.healthBarFill = UnlitMaterial("M_HealthFill", HealthFill, false);
            visuals.rangeLine = UnlitMaterial("M_RangeLine", RangeLine, false);
            visuals.chainLine = UnlitMaterial("M_ChainLightning", ChainLine, false);
            visuals.placementValid = UnlitMaterial("M_PlacementValid", PlacementValid, true);
            visuals.placementInvalid = UnlitMaterial("M_PlacementInvalid", PlacementInvalid, true);
            visuals.placementRemoved = UnlitMaterial("M_PlacementRemoved", PlacementRemoved, true);

            var particleMaterial = ParticleMaterial();
            visuals.impactVfx = ParticlePrefab("vfx_impact", particleMaterial, new BurstSpec
            {
                Count = 14, Lifetime = 0.35f, Speed = 2.2f, Size = 0.14f, Gravity = 0.6f, Radius = 0.2f,
                Start = ImpactStart, End = ImpactEnd,
            });
            visuals.deathVfx = ParticlePrefab("vfx_death", particleMaterial, new BurstSpec
            {
                Count = 20, Lifetime = 0.6f, Speed = 2.6f, Size = 0.16f, Gravity = 1.2f, Radius = 0.15f,
                Start = DeathStart, End = DeathEnd,
            });

            EditorUtility.SetDirty(visuals);
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Battle visuals ready.");
        }

        private static Material UnlitMaterial(string name, Color color, bool transparent)
        {
            var material = LoadOrCreateMaterial(name, UnlitShaderName);
            material.SetColor(BaseColorProperty, color);
            if (transparent)
            {
                MakeTransparent(material);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ParticleMaterial()
        {
            var material = LoadOrCreateMaterial("M_Particle", ParticleShaderName);
            material.SetColor(BaseColorProperty, Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material LoadOrCreateMaterial(string name, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"Shader '{shaderName}' not found: is URP installed?");
            }

            var path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            return material;
        }

        /// <summary>URP surface type "Transparent", alpha blending, no depth write.</summary>
        private static void MakeTransparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        private static GameObject ParticlePrefab(string name, Material material, BurstSpec spec)
        {
            var root = new GameObject(name);
            try
            {
                var system = root.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = system.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = spec.Lifetime;
                main.startLifetime = new ParticleSystem.MinMaxCurve(spec.Lifetime * 0.6f, spec.Lifetime);
                main.startSpeed = new ParticleSystem.MinMaxCurve(spec.Speed * 0.5f, spec.Speed);
                main.startSize = new ParticleSystem.MinMaxCurve(spec.Size * 0.6f, spec.Size);
                main.startColor = Color.white; // Colour comes from the colour-over-lifetime gradient.
                main.gravityModifier = spec.Gravity;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.stopAction = ParticleSystemStopAction.None;

                var emission = system.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)spec.Count) });

                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = spec.Radius;

                var colorOverLifetime = system.colorOverLifetime;
                colorOverLifetime.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(spec.Start, 0f), new GradientColorKey(spec.End, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
                colorOverLifetime.color = gradient;

                var sizeOverLifetime = system.sizeOverLifetime;
                sizeOverLifetime.enabled = true;
                sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

                var renderer = root.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                return PrefabUtility.SaveAsPrefabAsset(root, $"{VfxFolder}/{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private struct BurstSpec
        {
            public int Count;
            public float Lifetime;
            public float Speed;
            public float Size;
            public float Gravity;
            public float Radius;
            public Color Start;
            public Color End;
        }
    }
}
