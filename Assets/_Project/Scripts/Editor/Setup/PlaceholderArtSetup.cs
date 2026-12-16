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
    public static partial class PlaceholderArtSetup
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
            { "Iron", new Color(0.22f, 0.23f, 0.26f) },
            { "Bronze", new Color(0.72f, 0.48f, 0.22f) },
            { "Gold", new Color(0.95f, 0.76f, 0.22f) },
            { "Banner", new Color(0.20f, 0.36f, 0.78f) },
            { "RunnerYellow", new Color(0.95f, 0.80f, 0.20f) },
            { "BruteViolet", new Color(0.46f, 0.30f, 0.56f) },
            { "Wood", new Color(0.55f, 0.38f, 0.22f) },
            { "Roof", new Color(0.72f, 0.24f, 0.18f) },
            { "Ice", new Color(0.66f, 0.89f, 1.00f) },
            { "IceDeep", new Color(0.33f, 0.58f, 0.92f) },
            { "Glider", new Color(0.22f, 0.66f, 0.60f) },
            { "GliderWing", new Color(0.86f, 0.84f, 0.70f) },
            { "Shadow", new Color(0.05f, 0.06f, 0.05f) },
            { "Sun", new Color(1.00f, 0.62f, 0.16f) },
            { "SunCore", new Color(1.00f, 0.92f, 0.55f) },
            { "Marble", new Color(0.90f, 0.88f, 0.82f) },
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
            // Bridge deck, modelled along +Z: planks at the deck height, rails and posts.
            new ModelSpec("tile_bridge",
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.27f, 0f), new Vector3(0.72f, 0.06f, 1.02f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0.37f, 0.38f, 0f), new Vector3(0.05f, 0.05f, 1.02f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(-0.37f, 0.38f, 0f), new Vector3(0.05f, 0.05f, 1.02f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(0.37f, 0.18f, 0.42f), new Vector3(0.07f, 0.4f, 0.07f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(-0.37f, 0.18f, 0.42f), new Vector3(0.07f, 0.4f, 0.07f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(0.37f, 0.18f, -0.42f), new Vector3(0.07f, 0.4f, 0.07f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(-0.37f, 0.18f, -0.42f), new Vector3(0.07f, 0.4f, 0.07f))),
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
            new ModelSpec("enemy_runner",
                new Part(PrimitiveType.Capsule, "RunnerYellow", new Vector3(0f, 0.22f, 0f), new Vector3(0.22f, 0.22f, 0.22f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(0f, 0.31f, 0.1f), new Vector3(0.16f, 0.06f, 0.05f)),
                new Part(PrimitiveType.Cube, "RunnerYellow", new Vector3(0f, 0.28f, -0.14f), new Vector3(0.05f, 0.05f, 0.16f), new Vector3(-30f, 0f, 0f))),
            // Flying: the model is built around its origin (the view lifts it to flight height); the "Shadow"
            // child is kept on the ground by the view.
            new ModelSpec("enemy_glider",
                new Part(PrimitiveType.Capsule, "Glider", Vector3.zero, new Vector3(0.18f, 0.22f, 0.18f), new Vector3(90f, 0f, 0f)),
                new Part(PrimitiveType.Cube, "GliderWing", new Vector3(0f, 0.03f, -0.02f), new Vector3(0.9f, 0.025f, 0.22f)),
                new Part(PrimitiveType.Cube, "GliderWing", new Vector3(0f, 0.03f, -0.24f), new Vector3(0.3f, 0.02f, 0.1f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(0f, 0.04f, 0.19f), new Vector3(0.1f, 0.05f, 0.05f)),
                new Part(PrimitiveType.Cylinder, "Shadow", Vector3.zero, new Vector3(0.55f, 0.004f, 0.4f), default, "Shadow")),
            new ModelSpec("enemy_brute",
                new Part(PrimitiveType.Cube, "BruteViolet", new Vector3(0f, 0.3f, 0f), new Vector3(0.46f, 0.5f, 0.4f)),
                new Part(PrimitiveType.Cube, "Iron", new Vector3(0f, 0.52f, 0f), new Vector3(0.6f, 0.12f, 0.32f)),
                new Part(PrimitiveType.Cube, "Iron", new Vector3(0f, 0.32f, 0.21f), new Vector3(0.36f, 0.3f, 0.04f)),
                new Part(PrimitiveType.Cube, "BruteViolet", new Vector3(0f, 0.66f, 0.04f), new Vector3(0.2f, 0.18f, 0.2f))),

            // Cannon, levels 1-5: every level is taller and adds a distinct feature (ring, crenellations,
            // banner, gold trim) and more barrels, so merges are readable at a glance.
            new ModelSpec("tower_cannon_lv1",
                new Part(PrimitiveType.Cylinder, "Stone", new Vector3(0f, 0.15f, 0f), new Vector3(0.7f, 0.15f, 0.7f)),
                new Part(PrimitiveType.Sphere, "Iron", new Vector3(0f, 0.42f, 0f), new Vector3(0.32f, 0.32f, 0.32f), default, Turret),
                Barrel(0f, 0.45f, 0.22f, 0.12f, 0.15f)),
            new ModelSpec("tower_cannon_lv2",
                new Part(PrimitiveType.Cylinder, "Stone", new Vector3(0f, 0.2f, 0f), new Vector3(0.72f, 0.2f, 0.72f)),
                new Part(PrimitiveType.Cylinder, "Bronze", new Vector3(0f, 0.38f, 0f), new Vector3(0.78f, 0.03f, 0.78f)),
                new Part(PrimitiveType.Sphere, "Iron", new Vector3(0f, 0.56f, 0f), new Vector3(0.36f, 0.36f, 0.36f), default, Turret),
                Barrel(0f, 0.58f, 0.27f, 0.14f, 0.2f)),
            new ModelSpec("tower_cannon_lv3",
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.25f, 0f), new Vector3(0.8f, 0.5f, 0.8f)),
                Merlon(0.3f, 0.56f, 0.3f), Merlon(-0.3f, 0.56f, 0.3f), Merlon(0.3f, 0.56f, -0.3f), Merlon(-0.3f, 0.56f, -0.3f),
                new Part(PrimitiveType.Cube, "Iron", new Vector3(0f, 0.66f, 0f), new Vector3(0.38f, 0.22f, 0.4f), default, Turret),
                Barrel(-0.09f, 0.68f, 0.3f, 0.11f, 0.2f), Barrel(0.09f, 0.68f, 0.3f, 0.11f, 0.2f)),
            new ModelSpec("tower_cannon_lv4",
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.3f, 0f), new Vector3(0.82f, 0.6f, 0.82f)),
                new Part(PrimitiveType.Cube, "Banner", new Vector3(0f, 0.42f, 0f), new Vector3(0.85f, 0.1f, 0.85f)),
                Merlon(0.31f, 0.66f, 0.31f), Merlon(-0.31f, 0.66f, 0.31f), Merlon(0.31f, 0.66f, -0.31f), Merlon(-0.31f, 0.66f, -0.31f),
                new Part(PrimitiveType.Cube, "Bronze", new Vector3(0f, 0.8f, 0f), new Vector3(0.42f, 0.24f, 0.44f), default, Turret),
                Barrel(-0.1f, 0.82f, 0.38f, 0.13f, 0.26f), Barrel(0.1f, 0.82f, 0.38f, 0.13f, 0.26f)),
            new ModelSpec("tower_cannon_lv5",
                new Part(PrimitiveType.Cylinder, "Stone", new Vector3(0f, 0.36f, 0f), new Vector3(0.86f, 0.36f, 0.86f)),
                new Part(PrimitiveType.Cylinder, "Gold", new Vector3(0f, 0.18f, 0f), new Vector3(0.9f, 0.03f, 0.9f)),
                new Part(PrimitiveType.Cylinder, "Gold", new Vector3(0f, 0.62f, 0f), new Vector3(0.9f, 0.04f, 0.9f)),
                new Part(PrimitiveType.Cube, "Banner", new Vector3(0f, 0.42f, 0.42f), new Vector3(0.22f, 0.3f, 0.04f)),
                new Part(PrimitiveType.Sphere, "Gold", new Vector3(0f, 0.88f, 0f), new Vector3(0.46f, 0.46f, 0.46f), default, Turret),
                Barrel(-0.13f, 0.88f, 0.4f, 0.11f, 0.28f), Barrel(0f, 0.92f, 0.42f, 0.12f, 0.3f), Barrel(0.13f, 0.88f, 0.4f, 0.11f, 0.28f),
                new Part(PrimitiveType.Cube, "BaseCrystal", new Vector3(0f, 1.16f, 0f), new Vector3(0.14f, 0.14f, 0.14f), new Vector3(45f, 0f, 45f), Turret)),

            new ModelSpec("proj_cannonball",
                new Part(PrimitiveType.Sphere, "Iron", Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f))),

            // Archers, levels 1-5: a wooden watchtower that grows taller, gains a roof, a stone plinth,
            // a banner and gold trim; the crossbow on top (Turret) gets more arms.
            new ModelSpec("tower_archers_lv1",
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.3f, 0f), new Vector3(0.46f, 0.6f, 0.46f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.63f, 0f), new Vector3(0.62f, 0.06f, 0.62f)),
                CrossbowBody(0.72f), CrossbowArm(0.72f, 0, "Wood")),
            new ModelSpec("tower_archers_lv2",
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.38f, 0f), new Vector3(0.48f, 0.76f, 0.48f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.79f, 0f), new Vector3(0.64f, 0.06f, 0.64f)),
                CrossbowBody(0.88f), CrossbowArm(0.88f, 0, "Wood"),
                new Part(PrimitiveType.Cube, "Roof", new Vector3(0f, 1.12f, 0f), new Vector3(0.5f, 0.1f, 0.5f), new Vector3(0f, 45f, 0f))),
            new ModelSpec("tower_archers_lv3",
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.2f, 0f), new Vector3(0.62f, 0.4f, 0.62f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.6f, 0f), new Vector3(0.48f, 0.42f, 0.48f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.84f, 0f), new Vector3(0.66f, 0.06f, 0.66f)),
                CrossbowBody(0.93f), CrossbowArm(0.93f, 0, "Wood"), CrossbowArm(0.93f, 1, "Wood"),
                new Part(PrimitiveType.Cube, "Roof", new Vector3(0f, 1.18f, 0f), new Vector3(0.52f, 0.1f, 0.52f), new Vector3(0f, 45f, 0f))),
            new ModelSpec("tower_archers_lv4",
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.25f, 0f), new Vector3(0.64f, 0.5f, 0.64f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.7f, 0f), new Vector3(0.5f, 0.42f, 0.5f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.94f, 0f), new Vector3(0.68f, 0.06f, 0.68f)),
                CrossbowBody(1.03f), CrossbowArm(1.03f, 0, "Wood"), CrossbowArm(1.03f, 1, "Wood"),
                new Part(PrimitiveType.Cube, "Roof", new Vector3(0f, 1.28f, 0f), new Vector3(0.56f, 0.1f, 0.56f), new Vector3(0f, 45f, 0f)),
                new Part(PrimitiveType.Cube, "Roof", new Vector3(0f, 1.38f, 0f), new Vector3(0.34f, 0.1f, 0.34f), new Vector3(0f, 45f, 0f)),
                new Part(PrimitiveType.Cube, "Banner", new Vector3(0.28f, 0.6f, 0.26f), new Vector3(0.04f, 0.3f, 0.16f))),
            new ModelSpec("tower_archers_lv5",
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.3f, 0f), new Vector3(0.66f, 0.6f, 0.66f)),
                new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, 0.62f, 0f), new Vector3(0.7f, 0.05f, 0.7f)),
                new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, 0.84f, 0f), new Vector3(0.52f, 0.42f, 0.52f)),
                new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, 1.08f, 0f), new Vector3(0.7f, 0.06f, 0.7f)),
                CrossbowBody(1.17f), CrossbowArm(1.17f, 0, "Gold"), CrossbowArm(1.17f, 1, "Gold"), CrossbowArm(1.17f, 2, "Gold"),
                new Part(PrimitiveType.Cube, "Roof", new Vector3(0f, 1.42f, 0f), new Vector3(0.58f, 0.1f, 0.58f), new Vector3(0f, 45f, 0f)),
                new Part(PrimitiveType.Cube, "Roof", new Vector3(0f, 1.52f, 0f), new Vector3(0.36f, 0.1f, 0.36f), new Vector3(0f, 45f, 0f)),
                new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, 1.62f, 0f), new Vector3(0.1f, 0.1f, 0.1f), new Vector3(0f, 45f, 0f)),
                new Part(PrimitiveType.Cube, "Banner", new Vector3(0.29f, 0.7f, 0.27f), new Vector3(0.04f, 0.34f, 0.18f))),

            // Frost obelisk, levels 1-5: an ice crystal on a plinth; more and bigger crystals, then a floating
            // ring and a golden gem. It has no turret: the obelisk does not turn.
            new ModelSpec("tower_frost_lv1",
                new Part(PrimitiveType.Cylinder, "Stone", new Vector3(0f, 0.08f, 0f), new Vector3(0.6f, 0.08f, 0.6f)),
                Crystal(0f, 0f, 0.22f, 0.6f, "Ice")),
            new ModelSpec("tower_frost_lv2",
                new Part(PrimitiveType.Cylinder, "Stone", new Vector3(0f, 0.1f, 0f), new Vector3(0.64f, 0.1f, 0.64f)),
                Crystal(0f, 0f, 0.24f, 0.72f, "Ice"),
                Crystal(0.2f, 0.05f, 0.12f, 0.36f, "IceDeep"),
                Crystal(-0.18f, -0.08f, 0.1f, 0.3f, "IceDeep")),
            new ModelSpec("tower_frost_lv3",
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.15f, 0f), new Vector3(0.66f, 0.3f, 0.66f)),
                Crystal(0f, 0f, 0.26f, 0.84f, "Ice", 0.3f),
                Crystal(0.22f, 0.1f, 0.13f, 0.42f, "IceDeep", 0.3f),
                Crystal(-0.2f, 0.12f, 0.12f, 0.38f, "IceDeep", 0.3f),
                Crystal(0.02f, -0.22f, 0.12f, 0.4f, "IceDeep", 0.3f)),
            new ModelSpec("tower_frost_lv4",
                new Part(PrimitiveType.Cube, "Stone", new Vector3(0f, 0.18f, 0f), new Vector3(0.7f, 0.36f, 0.7f)),
                Crystal(0f, 0f, 0.28f, 0.95f, "Ice", 0.36f),
                Crystal(0.24f, 0.12f, 0.14f, 0.46f, "IceDeep", 0.36f),
                Crystal(-0.22f, 0.14f, 0.13f, 0.42f, "IceDeep", 0.36f),
                Crystal(0.02f, -0.24f, 0.13f, 0.44f, "IceDeep", 0.36f),
                new Part(PrimitiveType.Cylinder, "Ice", new Vector3(0f, 1.02f, 0f), new Vector3(0.62f, 0.015f, 0.62f))),
            new ModelSpec("tower_frost_lv5",
                new Part(PrimitiveType.Cylinder, "Stone", new Vector3(0f, 0.2f, 0f), new Vector3(0.78f, 0.2f, 0.78f)),
                new Part(PrimitiveType.Cylinder, "Gold", new Vector3(0f, 0.41f, 0f), new Vector3(0.8f, 0.02f, 0.8f)),
                Crystal(0f, 0f, 0.3f, 1.05f, "Ice", 0.42f),
                Crystal(0.26f, 0.12f, 0.15f, 0.5f, "IceDeep", 0.42f),
                Crystal(-0.24f, 0.14f, 0.14f, 0.46f, "IceDeep", 0.42f),
                Crystal(0.04f, -0.26f, 0.14f, 0.48f, "IceDeep", 0.42f),
                Crystal(-0.12f, -0.2f, 0.1f, 0.34f, "IceDeep", 0.42f),
                new Part(PrimitiveType.Cylinder, "Gold", new Vector3(0f, 1.15f, 0f), new Vector3(0.7f, 0.015f, 0.7f)),
                new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, 1.62f, 0f), new Vector3(0.14f, 0.14f, 0.14f), new Vector3(45f, 0f, 45f))),

            // Sun beacon (Mega tower): a tall marble tower with gold rings and a glowing sun on a swivel.
            // Twice the height of a level 5 tower, so it stands out on the board.
            new ModelSpec("tower_sun_beacon",
                new Part(PrimitiveType.Cylinder, "Marble", new Vector3(0f, 0.12f, 0f), new Vector3(0.9f, 0.12f, 0.9f)),
                new Part(PrimitiveType.Cylinder, "Gold", new Vector3(0f, 0.26f, 0f), new Vector3(0.84f, 0.03f, 0.84f)),
                new Part(PrimitiveType.Cylinder, "Marble", new Vector3(0f, 0.9f, 0f), new Vector3(0.46f, 0.62f, 0.46f)),
                new Part(PrimitiveType.Cylinder, "Gold", new Vector3(0f, 1.2f, 0f), new Vector3(0.52f, 0.03f, 0.52f)),
                new Part(PrimitiveType.Cylinder, "Gold", new Vector3(0f, 1.52f, 0f), new Vector3(0.6f, 0.04f, 0.6f)),
                new Part(PrimitiveType.Cube, "Marble", new Vector3(0.24f, 1.62f, 0f), new Vector3(0.08f, 0.2f, 0.08f)),
                new Part(PrimitiveType.Cube, "Marble", new Vector3(-0.24f, 1.62f, 0f), new Vector3(0.08f, 0.2f, 0.08f)),
                new Part(PrimitiveType.Cube, "Marble", new Vector3(0f, 1.62f, 0.24f), new Vector3(0.08f, 0.2f, 0.08f)),
                new Part(PrimitiveType.Cube, "Marble", new Vector3(0f, 1.62f, -0.24f), new Vector3(0.08f, 0.2f, 0.08f)),
                new Part(PrimitiveType.Sphere, "Sun", new Vector3(0f, 1.95f, 0f), new Vector3(0.5f, 0.5f, 0.5f), default, Turret),
                new Part(PrimitiveType.Sphere, "SunCore", new Vector3(0f, 1.95f, 0.16f), new Vector3(0.28f, 0.28f, 0.28f), default, Turret),
                new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, 1.95f, 0f), new Vector3(0.7f, 0.05f, 0.05f), new Vector3(0f, 0f, 45f), Turret),
                new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, 1.95f, 0f), new Vector3(0.7f, 0.05f, 0.05f), new Vector3(0f, 0f, -45f), Turret)),

            new ModelSpec("proj_arrow",
                new Part(PrimitiveType.Cube, "Wood", Vector3.zero, new Vector3(0.035f, 0.035f, 0.34f)),
                new Part(PrimitiveType.Cube, "Iron", new Vector3(0f, 0f, 0.18f), new Vector3(0.06f, 0.06f, 0.06f), new Vector3(0f, 0f, 45f))),
            new ModelSpec("proj_frost",
                new Part(PrimitiveType.Cube, "Ice", Vector3.zero, new Vector3(0.15f, 0.15f, 0.15f), new Vector3(45f, 0f, 45f))),
            new ModelSpec("proj_sunbolt",
                new Part(PrimitiveType.Sphere, "Sun", Vector3.zero, new Vector3(0.26f, 0.26f, 0.26f)),
                new Part(PrimitiveType.Sphere, "SunCore", new Vector3(0f, 0f, 0.06f), new Vector3(0.16f, 0.16f, 0.16f))),
        };

        /// <summary>Name of the child that TowerViewPresenter turns towards the target.</summary>
        private const string Turret = "Turret";

        /// <summary>A barrel pointing +Z (Unity cylinders are 2 units tall along Y, hence halfLength).</summary>
        private static Part Barrel(float x, float y, float z, float thickness, float halfLength)
        {
            return new Part(PrimitiveType.Cylinder, "Iron", new Vector3(x, y, z), new Vector3(thickness, halfLength, thickness), new Vector3(90f, 0f, 0f), Turret);
        }

        /// <summary>Crossbow stock on the swivel (Turret group), pointing +Z.</summary>
        private static Part CrossbowBody(float y)
        {
            return new Part(PrimitiveType.Cube, "Wood", new Vector3(0f, y, 0.04f), new Vector3(0.08f, 0.08f, 0.34f), default, Turret);
        }

        /// <summary>Bow arm number <paramref name="index"/> (0 = lowest, dark; the others use <paramref name="trim"/>).</summary>
        private static Part CrossbowArm(float y, int index, string trim)
        {
            return new Part(PrimitiveType.Cube, index == 0 ? "Dark" : trim, new Vector3(0f, y + 0.02f + index * 0.05f, 0.17f - index * 0.04f),
                new Vector3(0.36f - index * 0.06f, 0.035f, 0.035f), default, Turret);
        }

        /// <summary>An upright ice crystal (a cube turned 45°) standing on <paramref name="baseY"/>.</summary>
        private static Part Crystal(float x, float z, float width, float height, string material, float baseY = 0.16f)
        {
            return new Part(PrimitiveType.Cube, material, new Vector3(x, baseY + height * 0.5f, z), new Vector3(width, height, width), new Vector3(0f, 45f, 0f));
        }

        private static Part Merlon(float x, float y, float z)
        {
            return new Part(PrimitiveType.Cube, "Stone", new Vector3(x, y, z), new Vector3(0.16f, 0.16f, 0.16f));
        }

        [MenuItem("Tools/Setup/Placeholder Art", priority = 1)]
        public static void Run()
        {
            SetupUtility.EnsureFolder(MaterialsFolder);
            SetupUtility.EnsureFolder(PrefabsFolder);

            var materials = CreateMaterials();
            var registry = LoadOrCreateRegistry();
            var models = new List<ModelSpec>(CreateModels());
            models.AddRange(CreateContentModels());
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
            Debug.Log($"[Setup] Placeholder art: {models.Count} prefabs generated, {added} registry entries added.");
        }

        private static Dictionary<string, Material> CreateMaterials()
        {
            var shader = Shader.Find(LitShaderName);
            if (shader == null)
            {
                throw new System.InvalidOperationException($"Shader '{LitShaderName}' not found: is URP installed?");
            }

            var materials = new Dictionary<string, Material>();
            var palette = CreatePalette();
            AddContentColors(palette);
            foreach (var pair in palette)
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
                    piece.transform.SetParent(GetGroup(root.transform, part.Group), false);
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

        /// <summary>Child pivot (at the model origin) that groups parts moving together, e.g. a turret.</summary>
        private static Transform GetGroup(Transform root, string group)
        {
            if (string.IsNullOrEmpty(group))
            {
                return root;
            }

            var existing = root.Find(group);
            if (existing != null)
            {
                return existing;
            }

            var created = new GameObject(group).transform;
            created.SetParent(root, false);
            return created;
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

            /// <summary>Optional child object the part belongs to (null = model root).</summary>
            public readonly string Group;

            public Part(PrimitiveType shape, string material, Vector3 position, Vector3 scale, Vector3 euler = default, string group = null)
            {
                Shape = shape;
                Material = material;
                Position = position;
                Scale = scale;
                Euler = euler;
                Group = group;
            }
        }
    }
}
