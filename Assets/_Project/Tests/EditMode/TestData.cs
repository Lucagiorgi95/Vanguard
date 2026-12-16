using System.Collections.Generic;
using Game.Core.Data;
using Newtonsoft.Json.Linq;

namespace Game.Tests
{
    /// <summary>
    /// A small, valid data set as editable JSON objects. Tests break one thing at a time
    /// (e.g. <c>data.Enemies["enemies"][0]["speed"] = 500</c>) and check the report.
    /// Map "m1" is 6x6: spawn west [0,3], base east [5,3], straight road along y = 3, wave set "w1".
    /// Tower "gun" has 2 levels (config.towers.maxLevel = 2), single target, no crit.
    /// Deck: c_gun (structure), c_dmg (+50% damage, max 2), c_range (+50% range, physical), c_crit (+0.5 crit, gun),
    /// c_legend (legendary: weight 0, never offered). Levels need 100 EXP (+10 per level); no starting picks.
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
                    'combat': { 'maxDamageReduction': 0.9, 'projectileHitRadius': 0.1 },
                    'waves': { 'earlyCallExpPerSecond': 1 },
                    'towers': { 'maxLevel': 2 },
                    'experience': { 'firstLevelExp': 100, 'expIncreasePerLevel': 10, 'startingPicks': 0 },
                    'cards': { 'offerSize': 3, 'rerollsPerBattle': 2, 'reserveSlots': 1, 'cardMergeMode': 'placeOrUpgrade',
                               'rarityWeights': { 'common': 1, 'rare': 1, 'epic': 1, 'legendary': 0 },
                               'megaMinLevel': 2, 'megaGuaranteedLevel': 3, 'megaWeight': 1 },
                    'starterDeck': [ 'c_gun', 'c_dmg', 'c_range', 'c_crit', 'c_legend' ],
                    'deck': { 'maxStructures': 3, 'maxUpgrades': 4, 'maxPaths': 3, 'maxAbilities': 2, 'maxMegas': 1, 'maxDecks': 3 },
                    'collection': { 'maxCardLevel': 3, 'powerPerLevel': 0.5, 'startingCoins': 100,
                                    'levelCosts': [ { 'coins': 10, 'fragments': 0 }, { 'coins': 20, 'fragments': 5 } ] },
                    'rewards': { 'victoryCoins': 10, 'coinsPerStar': 5, 'defeatCoins': 2, 'fragmentsPerVictory': 5, 'fragmentCards': 2,
                                 'starHpThresholds': [0, 0.5, 1] },
                    'gameSpeed': { 'steps': [1, 2, 3] },
                    'debug': { 'testTowerId': 'gun' }
                }"),
                Enemies = JObject.Parse(@"{
                    'formatVersion': 1,
                    'enemies': [
                        { 'id': 'grunt', 'nameKey': 'enemy.grunt', 'model': 'enemy_grunt', 'movement': 'ground',
                          'maxHp': 10, 'speed': 2, 'baseDamage': 3, 'exp': 1 },
                        { 'id': 'tank', 'nameKey': 'enemy.tank', 'model': 'enemy_tank',
                          'maxHp': 100, 'speed': 1, 'baseDamage': 1, 'exp': 5, 'armor': 0.5 },
                        { 'id': 'bird', 'nameKey': 'enemy.bird', 'model': 'enemy_bird', 'movement': 'air',
                          'maxHp': 10, 'speed': 2, 'baseDamage': 1, 'exp': 1 }
                    ]
                }"),
                Towers = JObject.Parse(@"{
                    'formatVersion': 1,
                    'towers': [
                        { 'id': 'gun', 'nameKey': 'tower.gun', 'descriptionKey': 'tower.gun.desc', 'tags': ['physical'],
                          'levels': [
                            { 'model': 'gun1', 'damage': 5, 'range': 2, 'fireInterval': 1,
                              'projectileModel': 'bullet', 'projectileSpeed': 50 },
                            { 'model': 'gun2', 'damage': 10, 'range': 2.5, 'fireInterval': 0.5,
                              'projectileModel': 'bullet', 'projectileSpeed': 50 }
                          ] },
                        { 'id': 'big', 'nameKey': 'tower.gun', 'descriptionKey': 'tower.gun.desc', 'mega': true, 'targets': 'both',
                          'levels': [ { 'model': 'big1', 'damage': 100, 'range': 3, 'fireInterval': 1, 'projectileModel': 'bullet', 'projectileSpeed': 50 } ] }
                    ]
                }"),
                Cards = JObject.Parse(@"{
                    'formatVersion': 1,
                    'cards': [
                        { 'id': 'c_gun', 'nameKey': 'tower.gun', 'descriptionKey': 'tower.gun.desc', 'type': 'structure', 'rarity': 'common', 'tower': 'gun' },
                        { 'id': 'c_dmg', 'nameKey': 'card.dmg', 'descriptionKey': 'card.desc', 'type': 'upgrade', 'rarity': 'common', 'maxStacks': 2,
                          'upgrade': { 'scope': 'all', 'stat': 'damage', 'value': 0.5 } },
                        { 'id': 'c_range', 'nameKey': 'card.range', 'descriptionKey': 'card.desc', 'type': 'upgrade', 'rarity': 'rare',
                          'upgrade': { 'scope': 'tag', 'tag': 'physical', 'stat': 'range', 'value': 0.5 } },
                        { 'id': 'c_crit', 'nameKey': 'card.crit', 'descriptionKey': 'card.desc', 'type': 'upgrade', 'rarity': 'epic',
                          'upgrade': { 'scope': 'tower', 'tower': 'gun', 'stat': 'critChance', 'value': 0.5 } },
                        { 'id': 'c_legend', 'nameKey': 'card.legend', 'descriptionKey': 'card.desc', 'type': 'upgrade', 'rarity': 'legendary',
                          'upgrade': { 'scope': 'all', 'stat': 'fireRate', 'value': 1 } },
                        { 'id': 'c_detour', 'nameKey': 'card.path', 'descriptionKey': 'card.desc', 'type': 'path', 'rarity': 'common',
                          'path': { 'kind': 'detour', 'span': 3, 'depth': 2 } },
                        { 'id': 'c_junction', 'nameKey': 'card.path', 'descriptionKey': 'card.desc', 'type': 'path', 'rarity': 'common', 'maxStacks': 2,
                          'path': { 'kind': 'junction', 'span': 3, 'depth': 2 } },
                        { 'id': 'c_bridge', 'nameKey': 'card.path', 'descriptionKey': 'card.desc', 'type': 'path', 'rarity': 'common',
                          'path': { 'kind': 'bridge', 'span': 3, 'depth': 3 } },
                        { 'id': 'c_mega', 'nameKey': 'tower.gun', 'descriptionKey': 'tower.gun.desc', 'type': 'mega', 'rarity': 'legendary', 'tower': 'big' },
                        { 'id': 'c_blast', 'nameKey': 'card.path', 'descriptionKey': 'card.desc', 'type': 'ability', 'rarity': 'common',
                          'ability': { 'kind': 'areaDamage', 'cooldown': 10, 'radius': 1, 'damage': 4, 'damageType': 'fire',
                                       'effects': [ { 'type': 'slow', 'magnitude': 0.5, 'duration': 2 } ] } },
                        { 'id': 'c_nova', 'nameKey': 'card.path', 'descriptionKey': 'card.desc', 'type': 'ability', 'rarity': 'common',
                          'ability': { 'kind': 'nova', 'cooldown': 10, 'initialCooldown': 5, 'damage': 3, 'targets': 'air' } },
                        { 'id': 'c_boost', 'nameKey': 'card.path', 'descriptionKey': 'card.desc', 'type': 'ability', 'rarity': 'common',
                          'ability': { 'kind': 'towerBoost', 'cooldown': 10, 'stat': 'damage', 'value': 1, 'duration': 3 } },
                        { 'id': 'c_heal', 'nameKey': 'card.path', 'descriptionKey': 'card.desc', 'type': 'ability', 'rarity': 'common',
                          'ability': { 'kind': 'repairBase', 'cooldown': 10, 'heal': 4 } }
                    ]
                }"),
                Waves = JObject.Parse(@"{
                    'formatVersion': 1,
                    'waveSets': [
                        { 'id': 'w1', 'firstWaveDelay': 30, 'timeBetweenWaves': 3, 'hpGrowthPerWave': 0.5,
                          'waves': [
                            { 'groups': [ { 'enemy': 'grunt', 'count': 2, 'interval': 1 } ] },
                            { 'hpMultiplier': 2, 'groups': [ { 'enemy': 'grunt', 'count': 1, 'interval': 1, 'delay': 0.5 } ] }
                          ] }
                    ]
                }"),
                Chapters = JObject.Parse(@"{
                    'formatVersion': 1,
                    'chapters': [
                        { 'id': 'c1', 'nameKey': 'chapter.c1', 'maps': [
                            { 'id': 'm1', 'nameKey': 'map.m1', 'width': 6, 'height': 6, 'waveSet': 'w1',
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
                    'strings': { 'enemy.grunt': 'Fante', 'enemy.tank': 'Carro', 'enemy.bird': 'Uccello', 'card.path': 'Percorso', 'tower.gun': 'Fucile', 'tower.gun.desc': 'Spara', 'card.dmg': 'Danno', 'card.range': 'Gittata', 'card.crit': 'Critico', 'card.legend': 'Leggenda', 'card.desc': '+{0}%', 'chapter.c1': 'Capitolo', 'map.m1': 'Mappa', 'hud.hp': 'HP {0}/{1}' }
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
