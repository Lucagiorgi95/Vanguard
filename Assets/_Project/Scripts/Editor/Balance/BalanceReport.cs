using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Game.Core.Battle;
using Game.Core.Collection;
using Game.Core.Data;
using Game.Core.Simulation;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.Balance
{
    /// <summary>
    /// Plays every map with the balance bot and the starter deck, at a few card levels and seeds, and writes
    /// win rate, stars and base HP left to the console and to TestResults/balance.txt.
    /// Command line: -executeMethod Game.EditorTools.Balance.BalanceReport.RunBatch
    /// </summary>
    public static class BalanceReport
    {
        private const string DataFolder = "Assets/StreamingAssets/Data";
        private const string ReportPath = "TestResults/balance.txt";
        private const int Seeds = 6;
        private static readonly int[] CardLevels = { 1, 3, 5 };

        [MenuItem("Tools/Balance/Simulate All Maps")]
        public static void Run()
        {
            var result = new DataLoader().Load(new DirectoryDataSource(DataFolder));
            if (!result.Succeeded)
            {
                Debug.LogError("[Balance] Data has errors:\n" + result.Report);
                return;
            }

            var data = result.Data;
            var deck = BattleSession.StarterDeck(data);
            var report = new StringBuilder();
            report.AppendLine("map | card level | wins | avg stars | avg base HP | avg level | avg time | defeats at wave");
            foreach (var chapter in data.Chapters)
            {
                foreach (var map in chapter.Maps)
                {
                    foreach (var level in CardLevels)
                    {
                        report.AppendLine(Simulate(data, map.Id, deck, level));
                    }
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath) ?? ".");
            File.WriteAllText(ReportPath, report.ToString());
            Debug.Log("[Balance]\n" + report);
        }

        public static void RunBatch()
        {
            Run();
        }

        private static string Simulate(GameData data, string mapId, IReadOnlyList<CardDefinition> deck, int cardLevel)
        {
            var levels = new Dictionary<string, int>();
            foreach (var card in deck)
            {
                levels[card.Id] = cardLevel;
            }

            var cardLevels = new Game.Core.Collection.CardLevels(levels, data.Config.Collection);
            int wins = 0, stars = 0, baseHp = 0, battleLevel = 0;
            float time = 0f;
            var maxHp = 0;
            var lostAt = new List<int>();
            for (var seed = 1; seed <= Seeds; seed++)
            {
                var run = BattleSimulator.Run(data, mapId, deck, cardLevels, seed);
                wins += run.Victory ? 1 : 0;
                stars += run.Stars;
                baseHp += run.BaseHp;
                maxHp = run.BaseMaxHp;
                battleLevel += run.Level;
                time += run.Duration;
                if (!run.Victory)
                {
                    lostAt.Add(run.Wave);
                }
            }

            return string.Format(CultureInfo.InvariantCulture, "{0} | {1} | {2}/{3} | {4:0.0} | {5:0.0}/{6} | {7:0.0} | {8:0}s | {9}",
                mapId, cardLevel, wins, Seeds, (float)stars / Seeds, (float)baseHp / Seeds, maxHp, (float)battleLevel / Seeds, time / Seeds,
                lostAt.Count == 0 ? "-" : string.Join(", ", lostAt));
        }
    }
}
