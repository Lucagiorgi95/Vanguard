using System.Collections.Generic;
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
        public DebugConfig Debug { get; set; }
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

    /// <summary>Scaffolding used until waves arrive (M2).</summary>
    public sealed class DebugConfig
    {
        /// <summary>Enemy spawned periodically in the test battle.</summary>
        public string TestEnemyId { get; set; }

        public float TestSpawnIntervalSeconds { get; set; }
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
    }

    public sealed class CardsFile : DataFile
    {
        public List<CardDefinition> Cards { get; set; } = new List<CardDefinition>();
    }

    public sealed class CardDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }

        [JsonProperty(Required = Required.Always)]
        public string NameKey { get; set; }
    }

    public sealed class WavesFile : DataFile
    {
        public List<WaveSetDefinition> WaveSets { get; set; } = new List<WaveSetDefinition>();
    }

    public sealed class WaveSetDefinition
    {
        [JsonProperty(Required = Required.Always)]
        public string Id { get; set; }
    }

    // ---------------------------------------------------------------- strings_it.json

    public sealed class StringsFile : DataFile
    {
        [JsonProperty(Required = Required.Always)]
        public string Language { get; set; }

        public Dictionary<string, string> Strings { get; set; } = new Dictionary<string, string>();
    }
}
