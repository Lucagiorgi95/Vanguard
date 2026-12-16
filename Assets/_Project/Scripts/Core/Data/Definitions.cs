using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Grid;
using Newtonsoft.Json;

// Data-transfer classes mirroring the JSON files in StreamingAssets/Data.
// Property names match the JSON keys (camelCase in JSON, matched case-insensitively).
// Fields marked Required.Always make the loader fail with a clear message when missing.
namespace Game.Core.Data
{
    /// <summary>Every data file carries a format version so content can be migrated later.</summary>
    public abstract class DataFile
    {
        [JsonProperty(Required = Required.Always)]
        public int FormatVersion { get; set; }
    }

    // ---------------------------------------------------------------- config.json

    public sealed class GameConfig : DataFile
    {
        [JsonProperty(Required = Required.Always)]
        public BaseConfig Base { get; set; }

        [JsonProperty(Required = Required.Always)]
        public TileModelsConfig Tiles { get; set; }

        [JsonProperty(Required = Required.Always)]
        public CameraConfig Camera { get; set; }

        [JsonProperty(Required = Required.Always)]
        public CombatConfig Combat { get; set; }

        [JsonProperty(Required = Required.Always)]
        public WaveRulesConfig Waves { get; set; }

        [JsonProperty(Required = Required.Always)]
        public TowerRulesConfig Towers { get; set; }

        [JsonProperty(Required = Required.Always)]
        public ExperienceConfig Experience { get; set; }

        [JsonProperty(Required = Required.Always)]
        public CardRulesConfig Cards { get; set; }

        /// <summary>Card ids of the deck used until the deckbuilder exists (M5). Each id at most once.</summary>
        [JsonProperty(Required = Required.Always)]
        public List<string> StarterDeck { get; set; } = new List<string>();

        [JsonProperty(Required = Required.Always)]
        public GameSpeedConfig GameSpeed { get; set; }

        [JsonProperty(Required = Required.Always)]
        public DebugConfig Debug { get; set; }
    }

    /// <summary>
    /// Battle level curve. EXP needed to go from level L to L+1 = firstLevelExp + expIncreasePerLevel × (L − 1).
    /// </summary>
    public sealed class ExperienceConfig
    {
        [JsonProperty(Required = Required.Always)]
        public int FirstLevelExp { get; set; }

        [JsonProperty(Required = Required.Always)]
        public int ExpIncreasePerLevel { get; set; }

        /// <summary>Card picks granted when the battle starts, before the first wave.</summary>
        [JsonProperty(Required = Required.Always)]
        public int StartingPicks { get; set; }
    }

    /// <summary>How a Structure card for a tower type already on the map can be used (D12).</summary>
    public enum CardMergeMode
    {
        /// <summary>The card always places a new level-1 tower.</summary>
        PlaceOnly = 0,

        /// <summary>The card places a new tower or raises an existing tower of the same type by one level.</summary>
        PlaceOrUpgrade = 1,
    }

    public sealed class CardRulesConfig
    {
        /// <summary>Cards shown at each level-up.</summary>
        [JsonProperty(Required = Required.Always)]
        public int OfferSize { get; set; }

        /// <summary>Rerolls of the offer available in one battle.</summary>
        [JsonProperty(Required = Required.Always)]
        public int RerollsPerBattle { get; set; }

        /// <summary>Structure cards that can be set aside instead of being placed (D13).</summary>
        [JsonProperty(Required = Required.Always)]
        public int ReserveSlots { get; set; }

        [JsonProperty(Required = Required.Always)]
        public CardMergeMode CardMergeMode { get; set; }

        /// <summary>Relative draw weight of each rarity.</summary>
        [JsonProperty(Required = Required.Always)]
        public RarityWeights RarityWeights { get; set; }
    }

    public sealed class RarityWeights
    {
        [JsonProperty(Required = Required.Always)]
        public float Common { get; set; }

        [JsonProperty(Required = Required.Always)]
        public float Rare { get; set; }

        [JsonProperty(Required = Required.Always)]
        public float Epic { get; set; }

        [JsonProperty(Required = Required.Always)]
        public float Legendary { get; set; }

        public float For(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare: return Rare;
                case CardRarity.Epic: return Epic;
                case CardRarity.Legendary: return Legendary;
                default: return Common;
            }
        }
    }

    public sealed class GameSpeedConfig
    {
        /// <summary>Speed multipliers cycled by the speed button; the first is the speed at battle start.</summary>
        [JsonProperty(Required = Required.Always)]
        public List<float> Steps { get; set; } = new List<float>();
    }

    public sealed class CombatConfig
    {
        /// <summary>Cap on armour and magic resistance after every modifier (0.9 = at most −90% damage).</summary>
        [JsonProperty(Required = Required.Always)]
        public float MaxDamageReduction { get; set; }

        /// <summary>A projectile hits when it gets this close (cells) to its aim point.</summary>
        [JsonProperty(Required = Required.Always)]
        public float ProjectileHitRadius { get; set; }
    }

    public sealed class WaveRulesConfig
    {
        /// <summary>EXP granted per second of countdown skipped with "Chiama ondata".</summary>
        [JsonProperty(Required = Required.Always)]
        public float EarlyCallExpPerSecond { get; set; }
    }

    public sealed class TowerRulesConfig
    {
        /// <summary>Highest tower level reachable by merging. Every tower defines exactly this many levels.</summary>
        [JsonProperty(Required = Required.Always)]
        public int MaxLevel { get; set; }
    }

    public sealed class BaseConfig
    {
        /// <summary>Hit points of the player's base at the start of a battle.</summary>
        [JsonProperty(Required = Required.Always)]
        public int MaxHp { get; set; }
    }

    /// <summary>Model IDs used to draw the grid (resolved by the ModelRegistry).</summary>
    public sealed class TileModelsConfig
    {
        [JsonProperty(Required = Required.Always)]
        public string Ground { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string Road { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string Blocked { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string Spawn { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string Base { get; set; }

        /// <summary>Slab under the whole grid (1x1 model stretched to the map size); shows through the tile gaps.</summary>
        [JsonProperty(Required = Required.Always)]
        public string Board { get; set; }

        /// <summary>Bridge deck (Path cards, M4), modelled along +Z; optional, falls back to the road tile.</summary>
        public string Bridge { get; set; }
    }

    /// <summary>Tilted RTS-style camera tuning. Distances are in world units (1 unit = 1 cell).</summary>
    public sealed class CameraConfig
    {
        /// <summary>Keyboard/edge pan speed in units per second at the initial zoom (scales with zoom).</summary>
        public float PanSpeed { get; set; }

        /// <summary>World units moved per screen pixel of middle-mouse drag, per unit of camera distance.</summary>
        public float DragPanSensitivity { get; set; }

        public bool EdgePanEnabled { get; set; }

        /// <summary>Screen border (pixels) that triggers edge panning.</summary>
        public float EdgePanMarginPx { get; set; }

        public float ZoomMin { get; set; }

        public float ZoomMax { get; set; }

        /// <summary>Distance change per mouse-wheel notch.</summary>
        public float ZoomStep { get; set; }

        /// <summary>Exponential smoothing rate of the zoom (higher = snappier).</summary>
        public float ZoomSmoothing { get; set; }

        public float InitialZoom { get; set; }

        /// <summary>Q/E rotation speed in degrees per second.</summary>
        public float RotateSpeedDeg { get; set; }

        /// <summary>Camera tilt: 90 = top-down.</summary>
        public float PitchDeg { get; set; }

        public float InitialYawDeg { get; set; }

        /// <summary>
        /// Shifts the initial focus from the map centre towards the camera, in cells. With a tilted camera
        /// the near half of the map takes more screen space; this keeps the near edge (the base) in view.
        /// </summary>
        public float InitialFocusBackOffset { get; set; }

        /// <summary>How far (units) the camera focus may go past the grid edges.</summary>
        public float BoundsPadding { get; set; }
    }

    /// <summary>Prototype helpers, used until level-up cards drive tower placement (M3).</summary>
    public sealed class DebugConfig
    {
        /// <summary>Tower placed with the T key in the test battle.</summary>
        public string TestTowerId { get; set; }
    }

    // ---------------------------------------------------------------- enemies.json

    public enum MovementType
    {
        Ground = 0,
        Air = 1,
    }

    public sealed class EnemiesFile : DataFile
    {
        public List<EnemyDefinition> Enemies { get; set; } = new List<EnemyDefinition>();
    }

    public sealed class EnemyDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string NameKey { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string Model { get; set; }

        public MovementType Movement { get; set; } = MovementType.Ground;

        [JsonProperty(Required = Required.Always)]
        public float MaxHp { get; set; }

        /// <summary>Cells per second.</summary>
        [JsonProperty(Required = Required.Always)]
        public float Speed { get; set; }

        /// <summary>Damage dealt to the base when the enemy reaches it.</summary>
        [JsonProperty(Required = Required.Always)]
        public int BaseDamage { get; set; }

        /// <summary>Experience granted when killed (used from M3).</summary>
        [JsonProperty(Required = Required.Always)]
        public int Exp { get; set; }

        /// <summary>Fraction of physical damage ignored (0.4 = −40%).</summary>
        public float Armor { get; set; }

        /// <summary>Fraction of elemental damage ignored (magic shield).</summary>
        public float MagicResist { get; set; }
    }

    // ---------------------------------------------------------------- chapters.json

    public sealed class ChaptersFile : DataFile
    {
        public List<ChapterDefinition> Chapters { get; set; } = new List<ChapterDefinition>();
    }

    public sealed class ChapterDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string NameKey { get; set; }

        public List<MapDefinition> Maps { get; set; } = new List<MapDefinition>();
    }

    public sealed class MapDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string NameKey { get; set; }

        [JsonProperty(Required = Required.Always)]
        public int Width { get; set; }

        [JsonProperty(Required = Required.Always)]
        public int Height { get; set; }

        /// <summary>Id of the wave set in waves.json played on this map.</summary>
        [JsonProperty(Required = Required.Always)]
        public string WaveSet { get; set; }

        [JsonProperty(Required = Required.Always)]
        public List<SpawnDefinition> Spawns { get; set; } = new List<SpawnDefinition>();

        /// <summary>Cell of the player's base, written as [x, y].</summary>
        [JsonProperty(Required = Required.Always)]
        public GridCoord Base { get; set; }

        /// <summary>
        /// Initial roads: each road is a list of waypoints [x, y] joined by straight horizontal/vertical segments.
        /// Together they must connect every spawn to the base.
        /// </summary>
        [JsonProperty(Required = Required.Always)]
        public List<List<GridCoord>> Roads { get; set; } = new List<List<GridCoord>>();

        /// <summary>Obstacle cells (rocks, trees): neither walkable nor buildable.</summary>
        public List<GridCoord> Blocked { get; set; } = new List<GridCoord>();
    }

    public sealed class SpawnDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }

        [JsonProperty(Required = Required.Always)]
        public GridCoord Cell { get; set; }
    }

    // ---------------------------------------------------------------- towers / cards / waves (filled from M2-M3)

    public sealed class TowersFile : DataFile
    {
        public List<TowerDefinition> Towers { get; set; } = new List<TowerDefinition>();
    }

    public sealed class TowerDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string NameKey { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string DescriptionKey { get; set; }

        /// <summary>Synergy tags (Fisico, Fuoco, ...): upgrades can target every tower with a tag.</summary>
        public List<DamageType> Tags { get; set; } = new List<DamageType>();

        public TargetLayer Targets { get; set; } = TargetLayer.Ground;

        public TargetPriority DefaultPriority { get; set; } = TargetPriority.First;

        /// <summary>One entry per level, from level 1 to config.towers.maxLevel.</summary>
        [JsonProperty(Required = Required.Always)]
        public List<TowerLevelDefinition> Levels { get; set; } = new List<TowerLevelDefinition>();
    }

    /// <summary>Stats of a tower at one level. Every level has its own model, so merges are visible.</summary>
    public sealed class TowerLevelDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Model { get; set; }

        /// <summary>Damage per hit, before armour/resistance.</summary>
        [JsonProperty(Required = Required.Always)]
        public float Damage { get; set; }

        public DamageType DamageType { get; set; } = DamageType.Physical;

        /// <summary>Cells, from the tower's cell centre to the enemy.</summary>
        [JsonProperty(Required = Required.Always)]
        public float Range { get; set; }

        /// <summary>Seconds between shots.</summary>
        [JsonProperty(Required = Required.Always)]
        public float FireInterval { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string ProjectileModel { get; set; }

        /// <summary>Cells per second.</summary>
        [JsonProperty(Required = Required.Always)]
        public float ProjectileSpeed { get; set; }

        /// <summary>0 = single target; otherwise every enemy within this radius of the impact is hit.</summary>
        public float SplashRadius { get; set; }

        /// <summary>Chance (0-1) that a shot is critical.</summary>
        public float CritChance { get; set; }

        /// <summary>Damage multiplier of a critical shot.</summary>
        public float CritMultiplier { get; set; } = 1f;

        /// <summary>Status effects applied to every enemy hit.</summary>
        public List<StatusEffectDefinition> Effects { get; set; } = new List<StatusEffectDefinition>();
    }

    public sealed class CardsFile : DataFile
    {
        public List<CardDefinition> Cards { get; set; } = new List<CardDefinition>();
    }

    public enum CardType
    {
        /// <summary>Struttura: places a tower (or raises one, see CardMergeMode).</summary>
        Structure = 0,

        /// <summary>Potenziamento: a bonus for the rest of the battle.</summary>
        Upgrade = 1,

        /// <summary>Percorso: changes the road (M4).</summary>
        Path = 2,
    }

    public enum CardRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3,
    }

    public sealed class CardDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string NameKey { get; set; }

        /// <summary>Card text. Upgrade cards get the bonus in percent as {0}.</summary>
        [JsonProperty(Required = Required.Always)]
        public string DescriptionKey { get; set; }

        [JsonProperty(Required = Required.Always)]
        public CardType Type { get; set; }

        [JsonProperty(Required = Required.Always)]
        public CardRarity Rarity { get; set; }

        /// <summary>Structure cards: id of the tower in towers.json.</summary>
        public string Tower { get; set; }

        /// <summary>Upgrade cards: the bonus.</summary>
        public UpgradeDefinition Upgrade { get; set; }

        /// <summary>Path cards: the road change.</summary>
        public PathCardDefinition Path { get; set; }

        /// <summary>Upgrade and Path cards: how many times the card can be played in one battle (0 = no limit).</summary>
        public int MaxStacks { get; set; }
    }

    public enum PathKind
    {
        /// <summary>Replaces a straight stretch with a longer loop beside it.</summary>
        Detour = 0,

        /// <summary>Adds a loop beside a straight stretch and keeps the stretch: enemies alternate between the two.</summary>
        Junction = 1,

        /// <summary>A detour raised on a bridge: it can pass over obstacles and over other roads.</summary>
        Bridge = 2,
    }

    /// <summary>
    /// Shape of a Path card. The card works on <c>span</c> straight road cells (odd: the hovered cell is the middle);
    /// the new loop runs <c>depth</c> cells beside them, so the road gets 2 x depth cells longer.
    /// </summary>
    public sealed class PathCardDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public PathKind Kind { get; set; }

        [JsonProperty(Required = Required.Always)]
        public int Span { get; set; }

        [JsonProperty(Required = Required.Always)]
        public int Depth { get; set; }

        /// <summary>Cells the road gains: the loop is span + 2 x depth long and replaces span cells.</summary>
        public int ExtraLength => 2 * Depth;
    }

    public enum UpgradeScope
    {
        /// <summary>Every tower.</summary>
        All = 0,

        /// <summary>Towers with the synergy tag in "tag".</summary>
        Tag = 1,

        /// <summary>Towers of the type in "tower".</summary>
        Tower = 2,
    }

    public enum UpgradeStat
    {
        /// <summary>Damage × (1 + sum of bonuses).</summary>
        Damage = 0,

        /// <summary>Range × (1 + sum).</summary>
        Range = 1,

        /// <summary>Shots per second × (1 + sum).</summary>
        FireRate = 2,

        /// <summary>Splash radius × (1 + sum); single-target towers stay single-target.</summary>
        SplashRadius = 3,

        /// <summary>Critical chance + sum (absolute, capped at 1).</summary>
        CritChance = 4,
    }

    /// <summary>A battle-long bonus. Taking the card again adds the value again.</summary>
    public sealed class UpgradeDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public UpgradeScope Scope { get; set; }

        /// <summary>Scope "tag": the synergy tag.</summary>
        public DamageType Tag { get; set; }

        /// <summary>Scope "tower": the tower id.</summary>
        public string Tower { get; set; }

        [JsonProperty(Required = Required.Always)]
        public UpgradeStat Stat { get; set; }

        /// <summary>0.2 = +20% (CritChance: +0.2 absolute).</summary>
        [JsonProperty(Required = Required.Always)]
        public float Value { get; set; }
    }

    public sealed class WavesFile : DataFile
    {
        public List<WaveSetDefinition> WaveSets { get; set; } = new List<WaveSetDefinition>();
    }

    /// <summary>The sequence of waves of one map.</summary>
    public sealed class WaveSetDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }

        /// <summary>Countdown before the first wave (seconds): time to place the first towers.</summary>
        [JsonProperty(Required = Required.Always)]
        public float FirstWaveDelay { get; set; }

        /// <summary>Countdown started when a wave has finished spawning.</summary>
        [JsonProperty(Required = Required.Always)]
        public float TimeBetweenWaves { get; set; }

        /// <summary>Enemy HP × (1 + hpGrowthPerWave × waveIndex), waveIndex starting at 0.</summary>
        public float HpGrowthPerWave { get; set; }

        /// <summary>Enemy speed × (1 + speedGrowthPerWave × waveIndex).</summary>
        public float SpeedGrowthPerWave { get; set; }

        [JsonProperty(Required = Required.Always)]
        public List<WaveDefinition> Waves { get; set; } = new List<WaveDefinition>();
    }

    public sealed class WaveDefinition
    {
        /// <summary>Extra multipliers for special waves (e.g. a boss wave), on top of the per-wave growth.</summary>
        public float HpMultiplier { get; set; } = 1f;

        public float SpeedMultiplier { get; set; } = 1f;

        [JsonProperty(Required = Required.Always)]
        public List<SpawnGroupDefinition> Groups { get; set; } = new List<SpawnGroupDefinition>();
    }

    /// <summary>"count" enemies of one type, one every "interval" seconds, starting "delay" seconds into the wave.</summary>
    public sealed class SpawnGroupDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Enemy { get; set; }

        [JsonProperty(Required = Required.Always)]
        public int Count { get; set; }

        [JsonProperty(Required = Required.Always)]
        public float Interval { get; set; }

        public float Delay { get; set; }

        /// <summary>Spawn id on the map; null = rotate through every spawn.</summary>
        public string Spawn { get; set; }
    }

    // ---------------------------------------------------------------- strings_it.json

    public sealed class StringsFile : DataFile
    {
        [JsonProperty(Required = Required.Always)]
        public string Language { get; set; }

        public Dictionary<string, string> Strings { get; set; } = new Dictionary<string, string>();
    }
}
