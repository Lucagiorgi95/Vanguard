using System.IO;
using Game.Core.Data;
using Game.Core.Diagnostics;
using Game.Core.Events;
using Game.Core.Localization;
using Game.Presentation.Diagnostics;
using UnityEngine;

namespace Game.Presentation.Bootstrap
{
    /// <summary>
    /// Long-lived services shared by every scene: game data, strings, event bus, logger.
    /// Created by the Boot scene and kept with DontDestroyOnLoad. Any scene started directly
    /// in the Editor creates it on demand through <see cref="FindOrCreate"/>, so every scene can be played alone.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        private const string DataFolderName = "Data";

        public GameData Data { get; private set; }

        public ValidationReport Report { get; private set; }

        public LocalizationService Strings { get; private set; }

        public IEventBus Events { get; private set; }

        public IGameLogger Logger { get; private set; }

        /// <summary>True when the data loaded without errors and the game can run.</summary>
        public bool IsReady => Data != null && Report != null && !Report.HasErrors;

        public static GameRoot FindOrCreate()
        {
            var existing = FindAnyObjectByType<GameRoot>();
            if (existing != null)
            {
                return existing;
            }

            var host = new GameObject(nameof(GameRoot));
            DontDestroyOnLoad(host);
            var root = host.AddComponent<GameRoot>();
            root.Initialize();
            DevScreenshotCapture.AttachIfRequested(host);
            return root;
        }

        private void Initialize()
        {
            Logger = new UnityGameLogger();
            Events = new EventBus(Debug.LogException);

            var dataPath = Path.Combine(Application.streamingAssetsPath, DataFolderName);
            var result = new DataLoader().Load(new DirectoryDataSource(dataPath));
            Data = result.Data;
            Report = result.Report;
            Strings = new LocalizationService(Data?.Strings, Logger);
            LogReport(dataPath);
        }

        private void LogReport(string dataPath)
        {
            foreach (var warning in Report.Warnings)
            {
                Debug.LogWarning($"[Data] {warning}");
            }

            foreach (var error in Report.Errors)
            {
                Debug.LogError($"[Data] {error}");
            }

            if (IsReady)
            {
                Debug.Log($"[Data] Loaded from {dataPath}: {Data.EnemyList.Count} enemies, {Data.Maps.Count} maps, " +
                          $"{Data.Strings.Count} strings ({Report.Warnings.Count} warnings).");
            }
            else
            {
                Debug.LogError($"[Data] Game data is invalid ({Report.Errors.Count} errors). Fix the JSON files in {dataPath}.");
            }
        }
    }
}
