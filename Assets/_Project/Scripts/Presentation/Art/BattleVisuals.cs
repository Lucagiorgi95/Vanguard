using UnityEngine;

namespace Game.Presentation.Art
{
    /// <summary>
    /// Presentation-only tuning for the battle: materials for overlays, VFX prefabs and game-feel numbers.
    /// Balance values never live here (they are in the JSON data); this is how things look and feel.
    /// </summary>
    [CreateAssetMenu(fileName = "BattleVisuals", menuName = "Vanguard/Battle Visuals")]
    public sealed class BattleVisuals : ScriptableObject
    {
        [Header("Overlay materials")]
        public Material healthBarBack;
        public Material healthBarFill;
        public Material rangeLine;
        public Material placementValid;
        public Material placementInvalid;

        [Tooltip("Road cells a Path card would remove (preview).")]
        public Material placementRemoved;

        [Header("VFX prefabs (ParticleSystem on the root)")]
        public GameObject impactVfx;
        public GameObject deathVfx;

        [Header("Enemies")]
        [Tooltip("Seconds an enemy stays white after a hit.")]
        public float hitFlashDuration = 0.08f;

        public Color hitFlashColor = Color.white;

        [Tooltip("Health bar size in world units (width, height).")]
        public Vector2 healthBarSize = new Vector2(0.6f, 0.07f);

        [Tooltip("Gap between the top of the model and the health bar.")]
        public float healthBarMargin = 0.15f;

        [Header("Towers")]
        [Tooltip("Turret turn speed, degrees per second.")]
        public float turretTurnSpeed = 540f;

        [Header("Projectiles")]
        [Tooltip("Flight height of projectiles above the ground.")]
        public float projectileHeight = 0.55f;

        [Header("Damage numbers")]
        public float damageNumberLifetime = 0.8f;
        public float damageNumberRise = 0.9f;
        public float damageNumberFontSize = 3.5f;
        public float criticalNumberScale = 1.5f;
        public float damageNumberSpawnHeight = 0.9f;
        public Color damageNumberColor = Color.white;
        public Color criticalNumberColor = new Color(1f, 0.85f, 0.2f);
        public Color damageOverTimeColor = new Color(0.6f, 1f, 0.4f);

        [Tooltip("Poison/burn damage is summed and shown once every this many seconds.")]
        public float damageOverTimeNumberInterval = 0.5f;

        [Header("Tower level up (merge or card)")]
        public float levelUpVfxScale = 1.6f;
        public float levelUpTextHeight = 1.4f;
        public float levelUpTextScale = 1.6f;
        public Color levelUpTextColor = new Color(1f, 0.85f, 0.25f);

        [Header("VFX")]
        [Tooltip("Impact VFX scale for single-target shots (splash shots scale with the splash diameter).")]
        public float singleTargetImpactScale = 0.5f;

        [Header("Range indicator")]
        public float rangeLineWidth = 0.05f;
        public int rangeLineSegments = 64;
        public float rangeLineHeight = 0.05f;

        [Header("Placement")]
        [Tooltip("Height of the placement marker above the ground.")]
        public float placementMarkerHeight = 0.02f;

        [Header("Flying enemies and bridges")]
        [Tooltip("Height of flying enemies above the ground.")]
        public float flyerHeight = 1.3f;

        [Tooltip("Height of the bridge deck walked on by ground enemies.")]
        public float bridgeDeckHeight = 0.3f;

        [Tooltip("Vertical speed (units/s) when ground enemies step on or off a bridge.")]
        public float bridgeClimbSpeed = 1.5f;

        [Tooltip("Name of the child that is kept on the ground under a flying enemy.")]
        public string flyerShadowName = "Shadow";

        [Header("Abilities")]
        [Tooltip("Scale of the burst on each enemy hit by an ability.")]
        public float abilityHitVfxScale = 1.1f;

        [Tooltip("Burst scale per cell of radius at the point of an area ability.")]
        public float abilityAreaVfxScalePerCell = 1.6f;

        public float abilityTextScale = 1.8f;
        public float abilityTextHeight = 1.6f;
        public Color healTextColor = new Color(0.4f, 1f, 0.5f);
        public Color boostTextColor = new Color(1f, 0.6f, 0.3f);
        public string boostText = "+";

        [Header("Bosses")]
        [Tooltip("Screen shake (strength in world units, duration in seconds) when a boss appears, dies or hits the base.")]
        public Vector2 bossSpawnShake = new Vector2(0.25f, 0.6f);

        public Vector2 bossDeathShake = new Vector2(0.4f, 0.8f);
        public Vector2 bossBaseShake = new Vector2(0.6f, 1.0f);

        [Header("Chain lightning and healing")]
        public Material chainLine;
        public float chainLineWidth = 0.07f;
        public float chainLifetime = 0.18f;
        public Color healNumberColor = new Color(0.5f, 1f, 0.6f);
    }
}
