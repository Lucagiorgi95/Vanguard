using System;
using System.Collections.Generic;
using Game.Core.Grid;
using Game.Core.Pathfinding;

namespace Game.Core.Data
{
    /// <summary>
    /// Sanity limits used by the validator. They are not balance values: they only catch
    /// typos and absurd numbers (e.g. a speed of 500 written instead of 5.0).
    /// </summary>
    public static class ValidationLimits
    {
        public const int MinGridSize = 4;
        public const int MaxGridSize = 64;
        public const int MaxBaseHp = 1000;
        public const float MaxEnemyHp = 1_000_000f;
        public const float MaxEnemySpeed = 20f;
        public const int MaxBaseDamage = 1000;
        public const int MaxEnemyExp = 100_000;
        public const float MinCameraPitch = 10f;
        public const float MaxCameraPitch = 89f;
        public const float MaxSpawnIntervalSeconds = 600f;
    }

    /// <summary>
    /// Cross-file validation: missing or duplicate IDs, broken references, values out of range,
    /// and maps whose roads do not connect every spawn to the base.
    /// </summary>
    public sealed class DataValidator
    {
        private readonly Pathfinder _pathfinder = new Pathfinder();

        public void Validate(GameData data, ValidationReport report)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            ValidateConfig(data, report);
            ValidateEnemies(data, report);
            ValidateSimpleEntries(data.TowerList, t => t.Id, t => t.NameKey, "tower", DataFiles.Towers, data, report);
            ValidateSimpleEntries(data.CardList, c => c.Id, c => c.NameKey, "card", DataFiles.Cards, data, report);
            ValidateSimpleEntries(data.WaveSetList, w => w.Id, _ => null, "wave set", DataFiles.Waves, data, report);
            ValidateChapters(data, report);
        }

        private static void ValidateConfig(GameData data, ValidationReport report)
        {
            const string file = DataFiles.Config;
            var config = data.Config;

            CheckRange(config.Base.MaxHp, 1, ValidationLimits.MaxBaseHp, "base.maxHp", file, report);

            CheckNotEmpty(config.Tiles.Ground, "tiles.ground", file, report);
            CheckNotEmpty(config.Tiles.Road, "tiles.road", file, report);
            CheckNotEmpty(config.Tiles.Blocked, "tiles.blocked", file, report);
            CheckNotEmpty(config.Tiles.Spawn, "tiles.spawn", file, report);
            CheckNotEmpty(config.Tiles.Base, "tiles.base", file, report);
            CheckNotEmpty(config.Tiles.Board, "tiles.board", file, report);

            var camera = config.Camera;
            CheckPositive(camera.PanSpeed, "camera.panSpeed", file, report);
            CheckPositive(camera.DragPanSensitivity, "camera.dragPanSensitivity", file, report);
            CheckPositive(camera.ZoomMin, "camera.zoomMin", file, report);
            CheckPositive(camera.ZoomStep, "camera.zoomStep", file, report);
            CheckPositive(camera.ZoomSmoothing, "camera.zoomSmoothing", file, report);
            CheckPositive(camera.RotateSpeedDeg, "camera.rotateSpeedDeg", file, report);
            if (camera.EdgePanMarginPx < 0f)
            {
                report.AddError(file, $"camera.edgePanMarginPx must be >= 0 (was {camera.EdgePanMarginPx}).");
            }

            if (camera.InitialFocusBackOffset < 0f)
            {
                report.AddError(file, $"camera.initialFocusBackOffset must be >= 0 (was {camera.InitialFocusBackOffset}).");
            }

            if (camera.BoundsPadding < 0f)
            {
                report.AddError(file, $"camera.boundsPadding must be >= 0 (was {camera.BoundsPadding}).");
            }

            if (camera.ZoomMax < camera.ZoomMin)
            {
                report.AddError(file, $"camera.zoomMax ({camera.ZoomMax}) must be >= camera.zoomMin ({camera.ZoomMin}).");
            }
            else if (camera.InitialZoom < camera.ZoomMin || camera.InitialZoom > camera.ZoomMax)
            {
                report.AddError(file, $"camera.initialZoom ({camera.InitialZoom}) must be between zoomMin and zoomMax.");
            }

            CheckRange(camera.PitchDeg, ValidationLimits.MinCameraPitch, ValidationLimits.MaxCameraPitch, "camera.pitchDeg", file, report);

            var debug = config.Debug;
            if (string.IsNullOrEmpty(debug.TestEnemyId) || !data.Enemies.ContainsKey(debug.TestEnemyId))
            {
                report.AddError(file, $"debug.testEnemyId '{debug.TestEnemyId}' does not match any enemy in {DataFiles.Enemies}.");
            }

            CheckRange(debug.TestSpawnIntervalSeconds, float.Epsilon, ValidationLimits.MaxSpawnIntervalSeconds, "debug.testSpawnIntervalSeconds", file, report);
        }

        private static void ValidateEnemies(GameData data, ValidationReport report)
        {
            const string file = DataFiles.Enemies;
            CheckUniqueIds(data.EnemyList, e => e.Id, "enemy", file, report);
            foreach (var enemy in data.EnemyList)
            {
                if (enemy == null)
                {
                    report.AddError(file, "null entry in 'enemies'.");
                    continue;
                }

                var label = $"enemy '{enemy.Id}'";
                CheckStringKey(enemy.NameKey, label, file, data, report);
                CheckNotEmpty(enemy.Model, $"{label}.model", file, report);
                CheckRange(enemy.MaxHp, float.Epsilon, ValidationLimits.MaxEnemyHp, $"{label}.maxHp", file, report);
                CheckRange(enemy.Speed, float.Epsilon, ValidationLimits.MaxEnemySpeed, $"{label}.speed", file, report);
                CheckRange(enemy.BaseDamage, 0, ValidationLimits.MaxBaseDamage, $"{label}.baseDamage", file, report);
                CheckRange(enemy.Exp, 0, ValidationLimits.MaxEnemyExp, $"{label}.exp", file, report);
            }
        }

        private static void ValidateSimpleEntries<T>(
            IReadOnlyList<T> items,
            Func<T, string> getId,
            Func<T, string> getNameKey,
            string kind,
            string file,
            GameData data,
            ValidationReport report)
            where T : class
        {
            CheckUniqueIds(items, getId, kind, file, report);
            foreach (var item in items)
            {
                if (item == null)
                {
                    report.AddError(file, $"null {kind} entry.");
                    continue;
                }

                var nameKey = getNameKey(item);
                if (nameKey != null)
                {
                    CheckStringKey(nameKey, $"{kind} '{getId(item)}'", file, data, report);
                }
            }
        }

        private void ValidateChapters(GameData data, ValidationReport report)
        {
            const string file = DataFiles.Chapters;
            if (data.Chapters.Count == 0)
            {
                report.AddError(file, "at least one chapter is required.");
                return;
            }

            CheckUniqueIds(data.Chapters, c => c.Id, "chapter", file, report);
            var allMaps = new List<MapDefinition>();
            foreach (var chapter in data.Chapters)
            {
                if (chapter == null)
                {
                    report.AddError(file, "null chapter entry.");
                    continue;
                }

                CheckStringKey(chapter.NameKey, $"chapter '{chapter.Id}'", file, data, report);
                if (chapter.Maps.Count == 0)
                {
                    report.AddError(file, $"chapter '{chapter.Id}' has no maps.");
                }

                allMaps.AddRange(chapter.Maps);
            }

            // Map IDs are global: save files and unlocks refer to them without the chapter.
            CheckUniqueIds(allMaps, m => m.Id, "map", file, report);
            foreach (var map in allMaps)
            {
                if (map == null)
                {
                    report.AddError(file, "null map entry.");
                    continue;
                }

                ValidateMap(map, data, report);
            }
        }

        private void ValidateMap(MapDefinition map, GameData data, ValidationReport report)
        {
            const string file = DataFiles.Chapters;
            var label = $"map '{map.Id}'";
            CheckStringKey(map.NameKey, label, file, data, report);

            var sizeOk = CheckRange(map.Width, ValidationLimits.MinGridSize, ValidationLimits.MaxGridSize, $"{label}.width", file, report)
                         & CheckRange(map.Height, ValidationLimits.MinGridSize, ValidationLimits.MaxGridSize, $"{label}.height", file, report);
            if (!sizeOk)
            {
                return; // Every other check depends on the size.
            }

            var bounds = new GridMap(map.Width, map.Height);
            var cellsOk = true;

            if (map.Spawns.Count == 0)
            {
                report.AddError(file, $"{label} needs at least one spawn.");
                cellsOk = false;
            }

            CheckUniqueIds(map.Spawns, s => s.Id, $"{label} spawn", file, report);
            foreach (var spawn in map.Spawns)
            {
                if (!bounds.InBounds(spawn.Cell))
                {
                    report.AddError(file, $"{label} spawn '{spawn.Id}' at {spawn.Cell} is outside the {map.Width}x{map.Height} grid.");
                    cellsOk = false;
                }
                else if (!bounds.IsOnEdge(spawn.Cell))
                {
                    report.AddError(file, $"{label} spawn '{spawn.Id}' at {spawn.Cell} must be on the map edge.");
                }
            }

            if (!bounds.InBounds(map.Base))
            {
                report.AddError(file, $"{label} base at {map.Base} is outside the {map.Width}x{map.Height} grid.");
                cellsOk = false;
            }

            var roadCells = new HashSet<GridCoord>();
            var expanded = new List<GridCoord>();
            if (map.Roads.Count == 0)
            {
                report.AddError(file, $"{label} needs at least one road.");
                cellsOk = false;
            }

            for (var i = 0; i < map.Roads.Count; i++)
            {
                if (!MapBuilder.TryExpandPolyline(map.Roads[i], expanded, out var error))
                {
                    report.AddError(file, $"{label} road #{i}: {error}.");
                    cellsOk = false;
                    continue;
                }

                foreach (var cell in expanded)
                {
                    if (!bounds.InBounds(cell))
                    {
                        report.AddError(file, $"{label} road #{i} leaves the grid at {cell}.");
                        cellsOk = false;
                        break;
                    }

                    roadCells.Add(cell);
                }
            }

            foreach (var cell in map.Blocked)
            {
                if (!bounds.InBounds(cell))
                {
                    report.AddError(file, $"{label} blocked cell {cell} is outside the grid.");
                    cellsOk = false;
                }
                else if (roadCells.Contains(cell))
                {
                    report.AddError(file, $"{label} blocked cell {cell} lies on a road.");
                    cellsOk = false;
                }
            }

            if (!cellsOk)
            {
                return;
            }

            var grid = MapBuilder.Build(map);
            foreach (var spawn in map.Spawns)
            {
                if (!roadCells.Contains(spawn.Cell))
                {
                    report.AddError(file, $"{label} spawn '{spawn.Id}' at {spawn.Cell} is not on a road.");
                }
                else if (!_pathfinder.HasPath(grid, spawn.Cell, map.Base))
                {
                    report.AddError(file, $"{label} has no road from spawn '{spawn.Id}' {spawn.Cell} to the base {map.Base}.");
                }
            }
        }

        private static void CheckUniqueIds<T>(IEnumerable<T> items, Func<T, string> getId, string kind, string file, ValidationReport report)
            where T : class
        {
            var seen = new HashSet<string>();
            foreach (var item in items)
            {
                if (item == null)
                {
                    continue;
                }

                var id = getId(item);
                if (string.IsNullOrWhiteSpace(id))
                {
                    report.AddError(file, $"a {kind} has an empty id.");
                }
                else if (!seen.Add(id))
                {
                    report.AddError(file, $"duplicate {kind} id '{id}'.");
                }
            }
        }

        private static void CheckStringKey(string key, string owner, string file, GameData data, ValidationReport report)
        {
            if (string.IsNullOrEmpty(key))
            {
                report.AddError(file, $"{owner} has an empty nameKey.");
            }
            else if (!data.Strings.ContainsKey(key))
            {
                report.AddError(file, $"{owner}: string '{key}' is missing from {DataFiles.StringsItalian}.");
            }
        }

        private static void CheckNotEmpty(string value, string field, string file, ValidationReport report)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                report.AddError(file, $"{field} must not be empty.");
            }
        }

        private static void CheckPositive(float value, string field, string file, ValidationReport report)
        {
            if (!(value > 0f))
            {
                report.AddError(file, $"{field} must be > 0 (was {value}).");
            }
        }

        private static bool CheckRange(float value, float min, float max, string field, string file, ValidationReport report)
        {
            // Written with ! so that NaN fails too.
            if (!(value >= min && value <= max))
            {
                report.AddError(file, $"{field} must be between {min} and {max} (was {value}).");
                return false;
            }

            return true;
        }

        private static bool CheckRange(int value, int min, int max, string field, string file, ValidationReport report)
        {
            if (value < min || value > max)
            {
                report.AddError(file, $"{field} must be between {min} and {max} (was {value}).");
                return false;
            }

            return true;
        }
    }
}
