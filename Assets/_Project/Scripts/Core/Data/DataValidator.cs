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
        public const float MaxDamageReduction = 0.95f;
        public const int MinTowerLevels = 1;
        public const int MaxTowerLevels = 10;
        public const float MaxTowerDamage = 100_000f;
        public const float MaxTowerRange = 30f;
        public const float MinFireInterval = 0.05f;
        public const float MaxFireInterval = 60f;
        public const float MaxProjectileSpeed = 100f;
        public const float MaxSplashRadius = 10f;
        public const float MaxCritMultiplier = 10f;
        public const float MaxSlow = 0.9f;
        public const float MaxEffectDuration = 60f;
        public const float MaxDamagePerSecond = 100_000f;
        public const int MaxGroupCount = 1000;
        public const float MaxWaveMultiplier = 100f;
        public const float MaxGrowthPerWave = 10f;
        public const float MaxEarlyCallExpPerSecond = 100f;
        public const float MaxGameSpeed = 10f;
        public const int MaxExpPerLevel = 100_000;
        public const int MaxStartingPicks = 10;
        public const int MinOfferSize = 1;
        public const int MaxOfferSize = 5;
        public const int MaxRerolls = 100;
        public const int MaxReserveSlots = 5;
        public const float MaxRarityWeight = 10_000f;
        public const int MaxCardStacks = 100;
        public const float MaxUpgradeValue = 10f;
        public const int MaxPathSpan = 9;
        public const int MaxPathDepth = 6;
        public const int MinJunctionDepth = 2;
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
            ValidateTowers(data, report);
            ValidateCards(data, report);
            ValidateWaveSets(data, report);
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

            CheckRange(config.Combat.MaxDamageReduction, 0f, ValidationLimits.MaxDamageReduction, "combat.maxDamageReduction", file, report);
            CheckPositive(config.Combat.ProjectileHitRadius, "combat.projectileHitRadius", file, report);
            CheckRange(config.Waves.EarlyCallExpPerSecond, 0f, ValidationLimits.MaxEarlyCallExpPerSecond, "waves.earlyCallExpPerSecond", file, report);
            CheckRange(config.Towers.MaxLevel, ValidationLimits.MinTowerLevels, ValidationLimits.MaxTowerLevels, "towers.maxLevel", file, report);

            if (config.GameSpeed.Steps.Count == 0)
            {
                report.AddError(file, "gameSpeed.steps must list at least one speed.");
            }

            for (var i = 0; i < config.GameSpeed.Steps.Count; i++)
            {
                CheckRange(config.GameSpeed.Steps[i], float.Epsilon, ValidationLimits.MaxGameSpeed, $"gameSpeed.steps[{i}]", file, report);
            }

            var experience = config.Experience;
            CheckRange(experience.FirstLevelExp, 1, ValidationLimits.MaxExpPerLevel, "experience.firstLevelExp", file, report);
            CheckRange(experience.ExpIncreasePerLevel, 0, ValidationLimits.MaxExpPerLevel, "experience.expIncreasePerLevel", file, report);
            CheckRange(experience.StartingPicks, 0, ValidationLimits.MaxStartingPicks, "experience.startingPicks", file, report);

            var cards = config.Cards;
            CheckRange(cards.OfferSize, ValidationLimits.MinOfferSize, ValidationLimits.MaxOfferSize, "cards.offerSize", file, report);
            CheckRange(cards.RerollsPerBattle, 0, ValidationLimits.MaxRerolls, "cards.rerollsPerBattle", file, report);
            CheckRange(cards.ReserveSlots, 0, ValidationLimits.MaxReserveSlots, "cards.reserveSlots", file, report);
            var weights = cards.RarityWeights;
            CheckRange(weights.Common, 0f, ValidationLimits.MaxRarityWeight, "cards.rarityWeights.common", file, report);
            CheckRange(weights.Rare, 0f, ValidationLimits.MaxRarityWeight, "cards.rarityWeights.rare", file, report);
            CheckRange(weights.Epic, 0f, ValidationLimits.MaxRarityWeight, "cards.rarityWeights.epic", file, report);
            CheckRange(weights.Legendary, 0f, ValidationLimits.MaxRarityWeight, "cards.rarityWeights.legendary", file, report);

            ValidateStarterDeck(data, report);

            var debug = config.Debug;
            if (string.IsNullOrEmpty(debug.TestTowerId) || !data.Towers.ContainsKey(debug.TestTowerId))
            {
                report.AddError(file, $"debug.testTowerId '{debug.TestTowerId}' does not match any tower in {DataFiles.Towers}.");
            }
        }

        private static void ValidateStarterDeck(GameData data, ValidationReport report)
        {
            const string file = DataFiles.Config;
            var deck = data.Config.StarterDeck;
            if (deck.Count == 0)
            {
                report.AddError(file, "starterDeck is empty.");
                return;
            }

            var seen = new HashSet<string>();
            var structures = 0;
            foreach (var id in deck)
            {
                if (!seen.Add(id ?? string.Empty))
                {
                    report.AddError(file, $"starterDeck lists card '{id}' twice.");
                }

                if (string.IsNullOrEmpty(id) || !data.Cards.TryGetValue(id, out var card))
                {
                    report.AddError(file, $"starterDeck: card '{id}' does not exist in {DataFiles.Cards}.");
                }
                else if (card != null && card.Type == CardType.Structure)
                {
                    structures++;
                }
            }

            if (structures == 0)
            {
                report.AddError(file, "starterDeck has no Structure card: the player could never place a tower.");
            }
        }

        private static void ValidateCards(GameData data, ValidationReport report)
        {
            const string file = DataFiles.Cards;
            CheckUniqueIds(data.CardList, c => c.Id, "card", file, report);
            foreach (var card in data.CardList)
            {
                if (card == null)
                {
                    report.AddError(file, "null entry in 'cards'.");
                    continue;
                }

                var label = $"card '{card.Id}'";
                CheckStringKey(card.NameKey, label, file, data, report);
                CheckStringKey(card.DescriptionKey, $"{label} description", file, data, report);
                CheckRange(card.MaxStacks, 0, ValidationLimits.MaxCardStacks, $"{label}.maxStacks", file, report);
                switch (card.Type)
                {
                    case CardType.Structure:
                        if (string.IsNullOrEmpty(card.Tower) || !data.Towers.ContainsKey(card.Tower))
                        {
                            report.AddError(file, $"{label}: tower '{card.Tower}' does not exist in {DataFiles.Towers}.");
                        }

                        if (card.Upgrade != null || card.Path != null)
                        {
                            report.AddError(file, $"{label}: a Structure card cannot have an 'upgrade' or a 'path'.");
                        }

                        break;
                    case CardType.Upgrade:
                        ValidateUpgrade(card, label, data, report);
                        break;
                    case CardType.Path:
                        ValidatePath(card, label, report);
                        break;
                    default:
                        report.AddError(file, $"{label}: unknown type '{card.Type}'.");
                        break;
                }
            }
        }

        private static void ValidatePath(CardDefinition card, string label, ValidationReport report)
        {
            const string file = DataFiles.Cards;
            var path = card.Path;
            if (path == null)
            {
                report.AddError(file, $"{label}: a Path card needs a 'path' block.");
                return;
            }

            if (!string.IsNullOrEmpty(card.Tower) || card.Upgrade != null)
            {
                report.AddError(file, $"{label}: a Path card cannot have a 'tower' or an 'upgrade'.");
            }

            CheckRange(path.Span, 1, ValidationLimits.MaxPathSpan, $"{label}.path.span", file, report);
            if (path.Span % 2 == 0)
            {
                report.AddError(file, $"{label}: path.span must be odd (the hovered cell is the middle), was {path.Span}.");
            }

            // A junction loop needs a gap of free ground between its branches.
            var minDepth = path.Kind == PathKind.Junction ? ValidationLimits.MinJunctionDepth : 1;
            CheckRange(path.Depth, minDepth, ValidationLimits.MaxPathDepth, $"{label}.path.depth", file, report);
        }

        private static void ValidateUpgrade(CardDefinition card, string label, GameData data, ValidationReport report)
        {
            const string file = DataFiles.Cards;
            var upgrade = card.Upgrade;
            if (upgrade == null)
            {
                report.AddError(file, $"{label}: an Upgrade card needs an 'upgrade' block.");
                return;
            }

            if (!string.IsNullOrEmpty(card.Tower))
            {
                report.AddError(file, $"{label}: 'tower' is only for Structure cards (use upgrade.tower).");
            }

            if (card.Path != null)
            {
                report.AddError(file, $"{label}: a 'path' block is only for Path cards.");
            }

            if (upgrade.Scope == UpgradeScope.Tower && (string.IsNullOrEmpty(upgrade.Tower) || !data.Towers.ContainsKey(upgrade.Tower)))
            {
                report.AddError(file, $"{label}: upgrade.tower '{upgrade.Tower}' does not exist in {DataFiles.Towers}.");
            }

            var max = upgrade.Stat == UpgradeStat.CritChance ? 1f : ValidationLimits.MaxUpgradeValue;
            CheckRange(upgrade.Value, float.Epsilon, max, $"{label}.upgrade.value", file, report);
        }

        private static void ValidateTowers(GameData data, ValidationReport report)
        {
            const string file = DataFiles.Towers;
            var maxLevel = data.Config.Towers.MaxLevel;
            CheckUniqueIds(data.TowerList, t => t.Id, "tower", file, report);
            foreach (var tower in data.TowerList)
            {
                if (tower == null)
                {
                    report.AddError(file, "null entry in 'towers'.");
                    continue;
                }

                var label = $"tower '{tower.Id}'";
                CheckStringKey(tower.NameKey, label, file, data, report);
                CheckStringKey(tower.DescriptionKey, $"{label} description", file, data, report);
                if (tower.Levels.Count != maxLevel)
                {
                    report.AddError(file, $"{label} defines {tower.Levels.Count} levels; config.towers.maxLevel requires {maxLevel}.");
                }

                for (var i = 0; i < tower.Levels.Count; i++)
                {
                    var level = tower.Levels[i];
                    var levelLabel = $"{label} level {i + 1}";
                    if (level == null)
                    {
                        report.AddError(file, $"{levelLabel} is null.");
                        continue;
                    }

                    CheckNotEmpty(level.Model, $"{levelLabel}.model", file, report);
                    CheckNotEmpty(level.ProjectileModel, $"{levelLabel}.projectileModel", file, report);
                    CheckRange(level.Damage, float.Epsilon, ValidationLimits.MaxTowerDamage, $"{levelLabel}.damage", file, report);
                    CheckRange(level.Range, float.Epsilon, ValidationLimits.MaxTowerRange, $"{levelLabel}.range", file, report);
                    CheckRange(level.FireInterval, ValidationLimits.MinFireInterval, ValidationLimits.MaxFireInterval, $"{levelLabel}.fireInterval", file, report);
                    CheckRange(level.ProjectileSpeed, float.Epsilon, ValidationLimits.MaxProjectileSpeed, $"{levelLabel}.projectileSpeed", file, report);
                    CheckRange(level.SplashRadius, 0f, ValidationLimits.MaxSplashRadius, $"{levelLabel}.splashRadius", file, report);
                    CheckRange(level.CritChance, 0f, 1f, $"{levelLabel}.critChance", file, report);
                    CheckRange(level.CritMultiplier, 1f, ValidationLimits.MaxCritMultiplier, $"{levelLabel}.critMultiplier", file, report);
                    ValidateEffects(level.Effects, levelLabel, file, report);
                }
            }
        }

        private static void ValidateEffects(List<Combat.StatusEffectDefinition> effects, string owner, string file, ValidationReport report)
        {
            for (var i = 0; i < effects.Count; i++)
            {
                var effect = effects[i];
                if (effect == null)
                {
                    report.AddError(file, $"{owner} effect #{i} is null.");
                    continue;
                }

                var label = $"{owner} effect #{i} ({effect.Type})";
                CheckRange(effect.Duration, float.Epsilon, ValidationLimits.MaxEffectDuration, $"{label}.duration", file, report);
                switch (effect.Type)
                {
                    case Combat.StatusEffectType.Slow:
                        CheckRange(effect.Magnitude, float.Epsilon, ValidationLimits.MaxSlow, $"{label}.magnitude", file, report);
                        break;
                    case Combat.StatusEffectType.Poison:
                    case Combat.StatusEffectType.Burn:
                        CheckRange(effect.Magnitude, float.Epsilon, ValidationLimits.MaxDamagePerSecond, $"{label}.magnitude", file, report);
                        break;
                    case Combat.StatusEffectType.ArmorBreak:
                        CheckRange(effect.Magnitude, float.Epsilon, 1f, $"{label}.magnitude", file, report);
                        break;
                }
            }
        }

        private static void ValidateWaveSets(GameData data, ValidationReport report)
        {
            const string file = DataFiles.Waves;
            CheckUniqueIds(data.WaveSetList, w => w.Id, "wave set", file, report);
            foreach (var set in data.WaveSetList)
            {
                if (set == null)
                {
                    report.AddError(file, "null entry in 'waveSets'.");
                    continue;
                }

                var label = $"wave set '{set.Id}'";
                CheckRange(set.FirstWaveDelay, 0f, ValidationLimits.MaxSpawnIntervalSeconds, $"{label}.firstWaveDelay", file, report);
                CheckRange(set.TimeBetweenWaves, 0f, ValidationLimits.MaxSpawnIntervalSeconds, $"{label}.timeBetweenWaves", file, report);
                CheckRange(set.HpGrowthPerWave, 0f, ValidationLimits.MaxGrowthPerWave, $"{label}.hpGrowthPerWave", file, report);
                CheckRange(set.SpeedGrowthPerWave, 0f, ValidationLimits.MaxGrowthPerWave, $"{label}.speedGrowthPerWave", file, report);
                if (set.Waves.Count == 0)
                {
                    report.AddError(file, $"{label} has no waves.");
                }

                for (var w = 0; w < set.Waves.Count; w++)
                {
                    var wave = set.Waves[w];
                    var waveLabel = $"{label} wave {w + 1}";
                    CheckRange(wave.HpMultiplier, float.Epsilon, ValidationLimits.MaxWaveMultiplier, $"{waveLabel}.hpMultiplier", file, report);
                    CheckRange(wave.SpeedMultiplier, float.Epsilon, ValidationLimits.MaxWaveMultiplier, $"{waveLabel}.speedMultiplier", file, report);
                    if (wave.Groups.Count == 0)
                    {
                        report.AddError(file, $"{waveLabel} has no groups.");
                    }

                    for (var g = 0; g < wave.Groups.Count; g++)
                    {
                        var group = wave.Groups[g];
                        var groupLabel = $"{waveLabel} group {g + 1}";
                        if (string.IsNullOrEmpty(group.Enemy) || !data.Enemies.ContainsKey(group.Enemy))
                        {
                            report.AddError(file, $"{groupLabel}: enemy '{group.Enemy}' does not exist in {DataFiles.Enemies}.");
                        }

                        CheckRange(group.Count, 1, ValidationLimits.MaxGroupCount, $"{groupLabel}.count", file, report);
                        CheckRange(group.Interval, 0f, ValidationLimits.MaxSpawnIntervalSeconds, $"{groupLabel}.interval", file, report);
                        CheckRange(group.Delay, 0f, ValidationLimits.MaxSpawnIntervalSeconds, $"{groupLabel}.delay", file, report);
                    }
                }
            }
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
                CheckRange(enemy.Armor, 0f, ValidationLimits.MaxDamageReduction, $"{label}.armor", file, report);
                CheckRange(enemy.MagicResist, 0f, ValidationLimits.MaxDamageReduction, $"{label}.magicResist", file, report);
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
            ValidateMapWaveSet(map, label, data, report);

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

        /// <summary>The wave set must exist, and groups pinned to a spawn must name a spawn of this map.</summary>
        private static void ValidateMapWaveSet(MapDefinition map, string label, GameData data, ValidationReport report)
        {
            const string file = DataFiles.Chapters;
            if (string.IsNullOrEmpty(map.WaveSet) || !data.WaveSets.TryGetValue(map.WaveSet, out var set))
            {
                report.AddError(file, $"{label}: wave set '{map.WaveSet}' does not exist in {DataFiles.Waves}.");
                return;
            }

            var spawnIds = new HashSet<string>();
            foreach (var spawn in map.Spawns)
            {
                spawnIds.Add(spawn.Id);
            }

            for (var w = 0; w < set.Waves.Count; w++)
            {
                foreach (var group in set.Waves[w].Groups)
                {
                    if (!string.IsNullOrEmpty(group.Spawn) && !spawnIds.Contains(group.Spawn))
                    {
                        report.AddError(file, $"{label}: wave {w + 1} of '{set.Id}' uses spawn '{group.Spawn}', which this map does not have.");
                    }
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
