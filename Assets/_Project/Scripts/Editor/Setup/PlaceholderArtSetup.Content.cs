using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.EditorTools.Setup
{
    /// <summary>
    /// M6 placeholder models: seven more towers (5 levels each), the second Mega tower, the new enemies
    /// and bosses, and their projectiles. Same conventions as the rest of the placeholder art.
    /// Every tower level shares a plinth that grows and gains a ring (Lv2), corner studs (Lv3),
    /// a banner (Lv4) and a gold band (Lv5), so the level reads at a glance on any tower.
    /// </summary>
    public static partial class PlaceholderArtSetup
    {
        private const int TowerLevels = 5;
        private const float LevelScaleStep = 0.12f;

        private static void AddContentColors(Dictionary<string, Color> palette)
        {
            palette["Ember"] = new Color(1.00f, 0.42f, 0.10f);
            palette["Fire"] = new Color(1.00f, 0.78f, 0.22f);
            palette["Copper"] = new Color(0.80f, 0.46f, 0.26f);
            palette["Spark"] = new Color(0.55f, 0.85f, 1.00f);
            palette["Venom"] = new Color(0.45f, 0.85f, 0.25f);
            palette["Glass"] = new Color(0.80f, 0.95f, 0.90f);
            palette["Steel"] = new Color(0.55f, 0.58f, 0.62f);
            palette["Mystic"] = new Color(0.45f, 0.30f, 0.75f);
            palette["Slime"] = new Color(0.40f, 0.80f, 0.35f);
            palette["Storm"] = new Color(0.30f, 0.35f, 0.60f);
            palette["StormWing"] = new Color(0.60f, 0.65f, 0.85f);
            palette["RockDark"] = new Color(0.38f, 0.36f, 0.34f);
            palette["Queen"] = new Color(0.55f, 0.20f, 0.45f);
        }

        private static IEnumerable<ModelSpec> CreateContentModels()
        {
            var models = new List<ModelSpec>();
            models.AddRange(LeveledTower("brazier", "Stone", BrazierTop));
            models.AddRange(LeveledTower("tesla", "Iron", TeslaTop));
            models.AddRange(LeveledTower("venom", "Wood", VenomTop));
            models.AddRange(LeveledTower("mortar", "Stone", MortarTop));
            models.AddRange(LeveledTower("skyguard", "Wood", SkyguardTop));
            models.AddRange(LeveledTower("storm_spire", "RockDark", StormSpireTop));
            models.AddRange(LeveledTower("cinder", "Stone", CinderTop));
            models.Add(FrostCitadel());
            models.AddRange(Enemies());
            models.AddRange(Projectiles());
            return models;
        }

        // ------------------------------------------------------------ towers

        /// <summary>Five levels: a common plinth with level marks, plus the tower's own top scaled by level.</summary>
        private static IEnumerable<ModelSpec> LeveledTower(string id, string body, Func<int, float, float, IEnumerable<Part>> top)
        {
            for (var level = 1; level <= TowerLevels; level++)
            {
                var height = 0.12f + 0.07f * (level - 1);
                var width = 0.62f + 0.04f * (level - 1);
                var scale = 1f + LevelScaleStep * (level - 1);
                var parts = new List<Part>
                {
                    new Part(PrimitiveType.Cube, body, new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, width)),
                };
                if (level >= 2)
                {
                    parts.Add(new Part(PrimitiveType.Cylinder, "Bronze", new Vector3(0f, height, 0f), new Vector3(width * 0.95f, 0.02f, width * 0.95f)));
                }

                if (level >= 3)
                {
                    var corner = width * 0.5f - 0.05f;
                    foreach (var (x, z) in new[] { (corner, corner), (-corner, corner), (corner, -corner), (-corner, -corner) })
                    {
                        parts.Add(new Part(PrimitiveType.Cube, "Bronze", new Vector3(x, height + 0.04f, z), new Vector3(0.08f, 0.08f, 0.08f)));
                    }
                }

                if (level >= 4)
                {
                    parts.Add(new Part(PrimitiveType.Cube, "Banner", new Vector3(width * 0.5f + 0.01f, height * 0.6f, 0f), new Vector3(0.03f, height * 0.7f, 0.2f)));
                }

                if (level >= TowerLevels)
                {
                    parts.Add(new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, height * 0.5f, 0f), new Vector3(width + 0.03f, 0.05f, width + 0.03f)));
                }

                parts.AddRange(top(level, height, scale));
                yield return new ModelSpec($"tower_{id}_lv{level}", parts.ToArray());
            }
        }

        /// <summary>An iron bowl with flames; more flames at higher levels.</summary>
        private static IEnumerable<Part> BrazierTop(int level, float y, float s)
        {
            yield return new Part(PrimitiveType.Cylinder, "Iron", new Vector3(0f, y + 0.12f * s, 0f), new Vector3(0.1f, 0.12f * s, 0.1f));
            yield return new Part(PrimitiveType.Cylinder, "Iron", new Vector3(0f, y + 0.26f * s, 0f), new Vector3(0.48f * s, 0.06f, 0.48f * s));
            yield return new Part(PrimitiveType.Cube, "Ember", new Vector3(0f, y + 0.4f * s, 0f), new Vector3(0.22f * s, 0.22f * s, 0.22f * s), new Vector3(45f, 0f, 45f));
            for (var i = 1; i < (level + 1) / 2 + 1; i++)
            {
                var angle = i * 2.1f;
                yield return new Part(PrimitiveType.Cube, "Fire", new Vector3(Mathf.Cos(angle) * 0.13f * s, y + 0.36f * s, Mathf.Sin(angle) * 0.13f * s),
                    new Vector3(0.12f * s, 0.16f * s, 0.12f * s), new Vector3(0f, 30f * i, 45f));
            }
        }

        /// <summary>A copper pole wound with one coil ring per level and a spark sphere on top.</summary>
        private static IEnumerable<Part> TeslaTop(int level, float y, float s)
        {
            var poleHeight = 0.5f * s;
            yield return new Part(PrimitiveType.Cylinder, "Copper", new Vector3(0f, y + poleHeight * 0.5f, 0f), new Vector3(0.1f, poleHeight * 0.5f, 0.1f));
            for (var i = 0; i < level; i++)
            {
                yield return new Part(PrimitiveType.Cylinder, "Copper", new Vector3(0f, y + 0.1f + i * poleHeight / (level + 1), 0f), new Vector3(0.3f, 0.015f, 0.3f));
            }

            yield return new Part(PrimitiveType.Sphere, "Spark", new Vector3(0f, y + poleHeight + 0.08f, 0f), new Vector3(0.2f * s, 0.2f * s, 0.2f * s));
        }

        /// <summary>A big green flask; extra small flasks from level 3.</summary>
        private static IEnumerable<Part> VenomTop(int level, float y, float s)
        {
            yield return new Part(PrimitiveType.Sphere, "Venom", new Vector3(0f, y + 0.18f * s, 0f), new Vector3(0.34f * s, 0.34f * s, 0.34f * s));
            yield return new Part(PrimitiveType.Cylinder, "Glass", new Vector3(0f, y + 0.4f * s, 0f), new Vector3(0.1f, 0.08f * s, 0.1f));
            for (var i = 3; i <= level; i++)
            {
                var angle = i * 2.4f;
                yield return new Part(PrimitiveType.Sphere, "Venom", new Vector3(Mathf.Cos(angle) * 0.24f, y + 0.08f, Mathf.Sin(angle) * 0.24f), new Vector3(0.14f, 0.14f, 0.14f));
            }
        }

        /// <summary>A squat barrel aimed up at 45° on a swivel; a second barrel from level 3.</summary>
        private static IEnumerable<Part> MortarTop(int level, float y, float s)
        {
            yield return new Part(PrimitiveType.Cylinder, "Iron", new Vector3(0f, y + 0.06f, 0f), new Vector3(0.44f * s, 0.06f, 0.44f * s), default, Turret);
            var barrels = level >= 3 ? 2 : 1;
            for (var i = 0; i < barrels; i++)
            {
                var x = barrels == 1 ? 0f : (i == 0 ? -0.1f : 0.1f) * s;
                yield return new Part(PrimitiveType.Cylinder, "Dark", new Vector3(x, y + 0.2f * s, 0.06f), new Vector3(0.18f * s, 0.16f * s, 0.18f * s), new Vector3(45f, 0f, 0f), Turret);
            }
        }

        /// <summary>A tall post with a crossbow pointing up; more rails at higher levels.</summary>
        private static IEnumerable<Part> SkyguardTop(int level, float y, float s)
        {
            var post = 0.45f * s;
            yield return new Part(PrimitiveType.Cylinder, "Wood", new Vector3(0f, y + post * 0.5f, 0f), new Vector3(0.12f, post * 0.5f, 0.12f));
            var rails = 1 + (level - 1) / 2;
            for (var i = 0; i < rails; i++)
            {
                var x = (i - (rails - 1) * 0.5f) * 0.09f;
                yield return new Part(PrimitiveType.Cube, "Iron", new Vector3(x, y + post + 0.06f, 0.08f), new Vector3(0.05f, 0.05f, 0.34f), new Vector3(-30f, 0f, 0f), Turret);
            }

            yield return new Part(PrimitiveType.Cube, "Steel", new Vector3(0f, y + post + 0.02f, 0f), new Vector3(0.36f * s, 0.04f, 0.08f), default, Turret);
        }

        /// <summary>A dark spire with a floating spark crystal; taller each level.</summary>
        private static IEnumerable<Part> StormSpireTop(int level, float y, float s)
        {
            var spire = 0.55f * s;
            yield return new Part(PrimitiveType.Cube, "RockDark", new Vector3(0f, y + spire * 0.5f, 0f), new Vector3(0.18f, spire, 0.18f), new Vector3(0f, 45f, 0f));
            yield return new Part(PrimitiveType.Cube, "Spark", new Vector3(0f, y + spire + 0.16f, 0f), new Vector3(0.16f * s, 0.16f * s, 0.16f * s), new Vector3(45f, 0f, 45f));
            for (var i = 2; i <= level; i++)
            {
                yield return new Part(PrimitiveType.Cylinder, "Copper", new Vector3(0f, y + spire * (i - 1) / TowerLevels, 0f), new Vector3(0.28f, 0.015f, 0.28f));
            }
        }

        /// <summary>A small cannon on a swivel with a glowing ember at the breech.</summary>
        private static IEnumerable<Part> CinderTop(int level, float y, float s)
        {
            yield return new Part(PrimitiveType.Cylinder, "Iron", new Vector3(0f, y + 0.05f, 0f), new Vector3(0.36f * s, 0.05f, 0.36f * s), default, Turret);
            yield return new Part(PrimitiveType.Cylinder, "Dark", new Vector3(0f, y + 0.18f, 0.12f), new Vector3(0.1f * s, 0.16f * s, 0.1f * s), new Vector3(90f, 0f, 0f), Turret);
            yield return new Part(PrimitiveType.Cube, "Ember", new Vector3(0f, y + 0.2f, -0.08f), new Vector3(0.14f * s, 0.14f * s, 0.14f * s), new Vector3(45f, 0f, 45f), Turret);
            if (level >= 3)
            {
                yield return new Part(PrimitiveType.Cylinder, "Dark", new Vector3(0f, y + 0.3f, 0.1f), new Vector3(0.07f * s, 0.12f * s, 0.07f * s), new Vector3(90f, 0f, 0f), Turret);
            }
        }

        /// <summary>Mega tower: an ice keep with four turrets and a big floating crystal.</summary>
        private static ModelSpec FrostCitadel()
        {
            var parts = new List<Part>
            {
                new Part(PrimitiveType.Cylinder, "Marble", new Vector3(0f, 0.12f, 0f), new Vector3(0.92f, 0.12f, 0.92f)),
                new Part(PrimitiveType.Cylinder, "IceDeep", new Vector3(0f, 0.26f, 0f), new Vector3(0.86f, 0.03f, 0.86f)),
                new Part(PrimitiveType.Cube, "Ice", new Vector3(0f, 0.7f, 0f), new Vector3(0.5f, 0.9f, 0.5f)),
                new Part(PrimitiveType.Cube, "IceDeep", new Vector3(0f, 1.18f, 0f), new Vector3(0.6f, 0.08f, 0.6f)),
                new Part(PrimitiveType.Cube, "Ice", new Vector3(0f, 1.75f, 0f), new Vector3(0.3f, 0.3f, 0.3f), new Vector3(45f, 0f, 45f), Turret),
                new Part(PrimitiveType.Cube, "IceDeep", new Vector3(0f, 1.75f, 0f), new Vector3(0.18f, 0.5f, 0.18f), new Vector3(0f, 45f, 0f), Turret),
            };
            foreach (var (x, z) in new[] { (0.32f, 0.32f), (-0.32f, 0.32f), (0.32f, -0.32f), (-0.32f, -0.32f) })
            {
                parts.Add(new Part(PrimitiveType.Cylinder, "Marble", new Vector3(x, 0.55f, z), new Vector3(0.18f, 0.3f, 0.18f)));
                parts.Add(new Part(PrimitiveType.Cube, "Ice", new Vector3(x, 0.92f, z), new Vector3(0.12f, 0.16f, 0.12f), new Vector3(0f, 45f, 0f)));
            }

            return new ModelSpec("tower_frost_citadel", parts.ToArray());
        }

        // ------------------------------------------------------------ enemies

        private static IEnumerable<ModelSpec> Enemies()
        {
            yield return new ModelSpec("enemy_warden",
                new Part(PrimitiveType.Capsule, "Steel", new Vector3(0f, 0.32f, 0f), new Vector3(0.32f, 0.32f, 0.32f)),
                new Part(PrimitiveType.Cube, "Iron", new Vector3(0f, 0.32f, 0.2f), new Vector3(0.42f, 0.46f, 0.05f)),
                new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, 0.36f, 0.23f), new Vector3(0.1f, 0.1f, 0.02f)));
            yield return new ModelSpec("enemy_mystic",
                new Part(PrimitiveType.Capsule, "Mystic", new Vector3(0f, 0.3f, 0f), new Vector3(0.28f, 0.3f, 0.28f)),
                new Part(PrimitiveType.Cylinder, "Mystic", new Vector3(0f, 0.62f, 0f), new Vector3(0.34f, 0.02f, 0.34f)),
                new Part(PrimitiveType.Cube, "Mystic", new Vector3(0f, 0.72f, 0f), new Vector3(0.14f, 0.2f, 0.14f), new Vector3(0f, 45f, 10f)),
                new Part(PrimitiveType.Sphere, "Venom", new Vector3(0.22f, 0.5f, 0.1f), new Vector3(0.1f, 0.1f, 0.1f)));
            yield return new ModelSpec("enemy_slime",
                new Part(PrimitiveType.Sphere, "Slime", new Vector3(0f, 0.16f, 0f), new Vector3(0.5f, 0.32f, 0.5f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(0.08f, 0.24f, 0.2f), new Vector3(0.05f, 0.05f, 0.04f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(-0.08f, 0.24f, 0.2f), new Vector3(0.05f, 0.05f, 0.04f)));
            yield return new ModelSpec("enemy_slimelet",
                new Part(PrimitiveType.Sphere, "Slime", new Vector3(0f, 0.09f, 0f), new Vector3(0.24f, 0.18f, 0.24f)),
                new Part(PrimitiveType.Cube, "Dark", new Vector3(0f, 0.13f, 0.1f), new Vector3(0.08f, 0.03f, 0.03f)));
            yield return new ModelSpec("enemy_stormwing",
                new Part(PrimitiveType.Capsule, "Storm", Vector3.zero, new Vector3(0.24f, 0.3f, 0.24f), new Vector3(90f, 0f, 0f)),
                new Part(PrimitiveType.Cube, "StormWing", new Vector3(0.35f, 0.04f, -0.04f), new Vector3(0.6f, 0.03f, 0.3f), new Vector3(0f, 0f, 12f)),
                new Part(PrimitiveType.Cube, "StormWing", new Vector3(-0.35f, 0.04f, -0.04f), new Vector3(0.6f, 0.03f, 0.3f), new Vector3(0f, 0f, -12f)),
                new Part(PrimitiveType.Cube, "Spark", new Vector3(0f, 0.06f, 0.26f), new Vector3(0.1f, 0.06f, 0.06f)),
                new Part(PrimitiveType.Cylinder, "Shadow", Vector3.zero, new Vector3(0.8f, 0.004f, 0.5f), default, "Shadow"));
            yield return new ModelSpec("boss_colossus",
                new Part(PrimitiveType.Cube, "RockDark", new Vector3(0f, 0.55f, 0f), new Vector3(0.8f, 0.8f, 0.6f)),
                new Part(PrimitiveType.Cube, "Rock", new Vector3(0f, 1.08f, 0.05f), new Vector3(0.4f, 0.32f, 0.36f)),
                new Part(PrimitiveType.Cube, "Ember", new Vector3(0f, 1.1f, 0.24f), new Vector3(0.24f, 0.06f, 0.02f)),
                new Part(PrimitiveType.Cube, "Rock", new Vector3(0.52f, 0.5f, 0f), new Vector3(0.24f, 0.7f, 0.26f)),
                new Part(PrimitiveType.Cube, "Rock", new Vector3(-0.52f, 0.5f, 0f), new Vector3(0.24f, 0.7f, 0.26f)),
                new Part(PrimitiveType.Cube, "Rock", new Vector3(0.2f, 0.08f, 0f), new Vector3(0.26f, 0.16f, 0.3f)),
                new Part(PrimitiveType.Cube, "Rock", new Vector3(-0.2f, 0.08f, 0f), new Vector3(0.26f, 0.16f, 0.3f)));
            yield return new ModelSpec("boss_broodqueen",
                new Part(PrimitiveType.Capsule, "Queen", Vector3.zero, new Vector3(0.4f, 0.5f, 0.4f), new Vector3(90f, 0f, 0f)),
                new Part(PrimitiveType.Cube, "GliderWing", new Vector3(0.6f, 0.06f, -0.05f), new Vector3(1.0f, 0.04f, 0.5f), new Vector3(0f, 0f, 15f)),
                new Part(PrimitiveType.Cube, "GliderWing", new Vector3(-0.6f, 0.06f, -0.05f), new Vector3(1.0f, 0.04f, 0.5f), new Vector3(0f, 0f, -15f)),
                new Part(PrimitiveType.Cube, "Gold", new Vector3(0f, 0.22f, 0.32f), new Vector3(0.24f, 0.1f, 0.1f)),
                new Part(PrimitiveType.Sphere, "Queen", new Vector3(0f, 0f, -0.48f), new Vector3(0.3f, 0.26f, 0.4f)),
                new Part(PrimitiveType.Cylinder, "Shadow", Vector3.zero, new Vector3(1.4f, 0.004f, 0.9f), default, "Shadow"));
        }

        private static IEnumerable<ModelSpec> Projectiles()
        {
            yield return new ModelSpec("proj_ember",
                new Part(PrimitiveType.Sphere, "Ember", Vector3.zero, new Vector3(0.16f, 0.16f, 0.16f)));
            yield return new ModelSpec("proj_spark",
                new Part(PrimitiveType.Sphere, "Spark", Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f)));
            yield return new ModelSpec("proj_vial",
                new Part(PrimitiveType.Sphere, "Venom", Vector3.zero, new Vector3(0.14f, 0.14f, 0.14f)),
                new Part(PrimitiveType.Cube, "Glass", new Vector3(0f, 0.08f, 0f), new Vector3(0.05f, 0.06f, 0.05f)));
            yield return new ModelSpec("proj_shell",
                new Part(PrimitiveType.Sphere, "Dark", Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f)));
            yield return new ModelSpec("proj_bolt",
                new Part(PrimitiveType.Cube, "Iron", Vector3.zero, new Vector3(0.04f, 0.04f, 0.3f)));
            yield return new ModelSpec("proj_lightning",
                new Part(PrimitiveType.Cube, "Spark", Vector3.zero, new Vector3(0.08f, 0.08f, 0.5f)));
            yield return new ModelSpec("proj_frost_big",
                new Part(PrimitiveType.Cube, "Ice", Vector3.zero, new Vector3(0.3f, 0.3f, 0.3f), new Vector3(45f, 0f, 45f)));
        }
    }
}
