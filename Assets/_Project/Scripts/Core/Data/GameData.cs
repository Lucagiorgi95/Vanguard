using System.Collections.Generic;

namespace Game.Core.Data
{
    /// <summary>All game content, loaded once at boot. Read-only for the rest of the game.</summary>
    public sealed class GameData
    {
        public GameData(
            GameConfig config,
            EnemiesFile enemies,
            TowersFile towers,
            CardsFile cards,
            WavesFile waves,
            ChaptersFile chapters,
            StringsFile strings)
        {
            Config = config;
            EnemyList = enemies.Enemies;
            TowerList = towers.Towers;
            CardList = cards.Cards;
            WaveSetList = waves.WaveSets;
            Chapters = chapters.Chapters;
            Strings = strings.Strings;

            // Duplicates are reported by the validator; here the first entry wins.
            Enemies = ToLookup(EnemyList, e => e.Id);
            Towers = ToLookup(TowerList, t => t.Id);
            Cards = ToLookup(CardList, c => c.Id);
            WaveSets = ToLookup(WaveSetList, w => w.Id);

            var maps = new Dictionary<string, MapDefinition>();
            foreach (var chapter in Chapters)
            {
                foreach (var map in chapter.Maps)
                {
                    if (map?.Id != null && !maps.ContainsKey(map.Id))
                    {
                        maps.Add(map.Id, map);
                    }
                }
            }

            Maps = maps;
        }

        public GameConfig Config { get; }

        public IReadOnlyList<EnemyDefinition> EnemyList { get; }

        public IReadOnlyList<TowerDefinition> TowerList { get; }

        public IReadOnlyList<CardDefinition> CardList { get; }

        public IReadOnlyList<WaveSetDefinition> WaveSetList { get; }

        public IReadOnlyList<ChapterDefinition> Chapters { get; }

        public IReadOnlyDictionary<string, EnemyDefinition> Enemies { get; }

        public IReadOnlyDictionary<string, TowerDefinition> Towers { get; }

        public IReadOnlyDictionary<string, CardDefinition> Cards { get; }

        public IReadOnlyDictionary<string, WaveSetDefinition> WaveSets { get; }

        public IReadOnlyDictionary<string, MapDefinition> Maps { get; }

        public IReadOnlyDictionary<string, string> Strings { get; }

        /// <summary>First map of the first chapter (default for test battles).</summary>
        public MapDefinition FirstMap => Chapters.Count > 0 && Chapters[0].Maps.Count > 0 ? Chapters[0].Maps[0] : null;

        /// <summary>The map after <paramref name="mapId"/> in the same chapter, or null (last map, or unknown id).</summary>
        public MapDefinition NextMap(string mapId)
        {
            foreach (var chapter in Chapters)
            {
                for (var i = 0; i < chapter.Maps.Count - 1; i++)
                {
                    if (chapter.Maps[i].Id == mapId)
                    {
                        return chapter.Maps[i + 1];
                    }
                }
            }

            return null;
        }

        /// <summary>The map before <paramref name="mapId"/> in the same chapter, or null (first map, or unknown id).</summary>
        public MapDefinition PreviousMap(string mapId)
        {
            foreach (var chapter in Chapters)
            {
                for (var i = 1; i < chapter.Maps.Count; i++)
                {
                    if (chapter.Maps[i].Id == mapId)
                    {
                        return chapter.Maps[i - 1];
                    }
                }
            }

            return null;
        }

        private static Dictionary<string, T> ToLookup<T>(IEnumerable<T> items, System.Func<T, string> getId)
        {
            var lookup = new Dictionary<string, T>();
            foreach (var item in items)
            {
                var id = item == null ? null : getId(item);
                if (id != null && !lookup.ContainsKey(id))
                {
                    lookup.Add(id, item);
                }
            }

            return lookup;
        }
    }
}
