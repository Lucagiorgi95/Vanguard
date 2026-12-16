using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Tests
{
    /// <summary>
    /// A small, valid data set as editable JSON objects. Tests break one thing at a time
    /// (e.g. <c>data.Enemies["enemies"][0]["speed"] = 500</c>) and check the report.
    /// Map "m1" is 6x6: spawn west [0,3], base east [5,3], straight road along y = 3.
    /// </summary>
    public sealed class TestData
    {
        public JObject Config { get; private set; }

        public JObject Enemies { get; private set; }

        public JObject Towers { get; private set; }

        public JObject Cards { get; private set; }

        public JObject Waves { get; private set; }

        public JObject Chapters { get; private set; }

        public JObject Strings { get; private set; }

        /// <summary>Files to leave out of the source (to test "file not found").</summary>
        public HashSet<string> Missing { get; } = new HashSet<string>();

        /// <summary>Raw text overrides (to test malformed JSON).</summary>
        public Dictionary<string, string> RawOverrides { get; } = new Dictionary<string, string>();

        public JObject Map => (JObject)Chapters["chapters"][0]["maps"][0];

        public static TestData Valid()
        {
            return new TestData
            {
                Config = JObject.Parse(@"{
                    'formatVersion': 1,
                    'base': { 'maxHp': 10 },
                    'tiles': { 'ground': 'g', 'road': 'r', 'blocked': 'b', 'spawn': 's', 'base': 'h', 'board': 'p' },
                    'camera': {
                        'panSpeed': 10, 'dragPanSensitivity': 0.001, 'edgePanEnabled': true, 'edgePanMarginPx': 10,
                        'zoomMin': 5, 'zoomMax': 30, 'zoomStep': 2, 'zoomSmoothing': 10, 'initialZoom': 15,
                        'rotateSpeedDeg': 90, 'pitchDeg': 55, 'initialYawDeg': 0, 'boundsPadding': 2
                    },
                    'debug': { 'testEnemyId': 'grunt', 'testSpawnIntervalSeconds': 1 }
                }"),
                Enemies = JObject.Parse(@"{
                    'formatVersion': 1,
                    'enemies': [
                        { 'id': 'grunt', 'nameKey': 'enemy.grunt', 'model': 'enemy_grunt', 'movement': 'ground',
                          'maxHp': 10, 'speed': 2, 'baseDamage': 3, 'exp': 1 }
                    ]
                }"),
                Towers = JObject.Parse("{ 'formatVersion': 1, 'towers': [] }"),
                Cards = JObject.Parse("{ 'formatVersion': 1, 'cards': [] }"),
                Waves = JObject.Parse("{ 'formatVersion': 1, 'waveSets': [] }"),
                Chapters = JObject.Parse(@"{
                    'formatVersion': 1,
                    'chapters': [
                        { 'id': 'c1', 'nameKey': 'chapter.c1', 'maps': [
                            { 'id': 'm1', 'nameKey': 'map.m1', 'width': 6, 'height': 6,
                              'spawns': [ { 'id': 'west', 'cell': [0, 3] } ],
                              'base': [5, 3],
                              'roads': [ [ [0, 3], [5, 3] ] ],
                              'blocked': [ [2, 1] ] }
                        ] }
                    ]
                }"),
                Strings = JObject.Parse(@"{
                    'formatVersion': 1,
                    'language': 'it',
                    'strings': { 'enemy.grunt': 'Fante', 'chapter.c1': 'Capitolo', 'map.m1': 'Mappa', 'hud.hp': 'HP {0}/{1}' }
                }"),
            };
        }

        public IDataSource ToSource()
        {
            var files = new Dictionary<string, string>
            {
                { DataFiles.Config, Config.ToString() },
                { DataFiles.Enemies, Enemies.ToString() },
                { DataFiles.Towers, Towers.ToString() },
                { DataFiles.Cards, Cards.ToString() },
                { DataFiles.Waves, Waves.ToString() },
                { DataFiles.Chapters, Chapters.ToString() },
                { DataFiles.StringsItalian, Strings.ToString() },
            };

            foreach (var pair in RawOverrides)
            {
                files[pair.Key] = pair.Value;
            }

            foreach (var name in Missing)
            {
                files.Remove(name);
            }

            return new InMemoryDataSource(files);
        }

        public DataLoadResult Load()
        {
            return new DataLoader().Load(ToSource());
        }

        private sealed class InMemoryDataSource : IDataSource
        {
            private readonly Dictionary<string, string> _files;

            public InMemoryDataSource(Dictionary<string, string> files)
            {
                _files = files;
            }

            public bool TryRead(string fileName, out string json)
            {
                return _files.TryGetValue(fileName, out json);
            }
        }
    }
}
