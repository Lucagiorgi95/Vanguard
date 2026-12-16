using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Game.Core.Data
{
    /// <summary>Names of the data files in StreamingAssets/Data.</summary>
    public static class DataFiles
    {
        /// <summary>Format version understood by this build. Bump it when a file layout changes.</summary>
        public const int CurrentFormatVersion = 1;

        public const string Config = "config.json";
        public const string Towers = "towers.json";
        public const string Enemies = "enemies.json";
        public const string Cards = "cards.json";
        public const string Waves = "waves.json";
        public const string Chapters = "chapters.json";
        public const string StringsItalian = "strings_it.json";
    }

    /// <summary>Where the loader reads JSON from (disk in the game, memory in tests).</summary>
    public interface IDataSource
    {
        bool TryRead(string fileName, out string json);
    }

    /// <summary>Reads files from a folder on disk (StreamingAssets/Data in the game).</summary>
    public sealed class DirectoryDataSource : IDataSource
    {
        private readonly string _directory;

        public DirectoryDataSource(string directory)
        {
            _directory = directory;
        }

        public bool TryRead(string fileName, out string json)
        {
            var path = Path.Combine(_directory, fileName);
            if (!File.Exists(path))
            {
                json = null;
                return false;
            }

            json = File.ReadAllText(path);
            return true;
        }
    }

    public sealed class DataLoadResult
    {
        public DataLoadResult(GameData data, ValidationReport report)
        {
            Data = data;
            Report = report;
        }

        /// <summary>Null if a file is missing or cannot be parsed.</summary>
        public GameData Data { get; }

        public ValidationReport Report { get; }

        public bool Succeeded => Data != null && !Report.HasErrors;
    }

    /// <summary>
    /// Loads every data file, then validates the whole set.
    /// Unknown JSON fields are errors: they are almost always typos.
    /// </summary>
    public sealed class DataLoader
    {
        private readonly JsonSerializerSettings _settings = CreateSettings();

        public static JsonSerializerSettings CreateSettings()
        {
            var settings = new JsonSerializerSettings
            {
                MissingMemberHandling = MissingMemberHandling.Error,
            };
            settings.Converters.Add(new GridCoordJsonConverter());
            settings.Converters.Add(new StringEnumConverter());
            return settings;
        }

        public DataLoadResult Load(IDataSource source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            var report = new ValidationReport();
            var config = Read<GameConfig>(source, DataFiles.Config, report);
            var enemies = Read<EnemiesFile>(source, DataFiles.Enemies, report);
            var towers = Read<TowersFile>(source, DataFiles.Towers, report);
            var cards = Read<CardsFile>(source, DataFiles.Cards, report);
            var waves = Read<WavesFile>(source, DataFiles.Waves, report);
            var chapters = Read<ChaptersFile>(source, DataFiles.Chapters, report);
            var strings = Read<StringsFile>(source, DataFiles.StringsItalian, report);

            if (report.HasErrors)
            {
                return new DataLoadResult(null, report);
            }

            var data = new GameData(config, enemies, towers, cards, waves, chapters, strings);
            new DataValidator().Validate(data, report);
            return new DataLoadResult(data, report);
        }

        private T Read<T>(IDataSource source, string fileName, ValidationReport report) where T : DataFile
        {
            if (!source.TryRead(fileName, out var json))
            {
                report.AddError(fileName, "file not found.");
                return null;
            }

            T result;
            try
            {
                result = JsonConvert.DeserializeObject<T>(json, _settings);
            }
            catch (JsonException exception)
            {
                // Newtonsoft messages already contain the JSON path, line and position.
                report.AddError(fileName, exception.Message);
                return null;
            }

            if (result == null)
            {
                report.AddError(fileName, "file is empty.");
                return null;
            }

            if (result.FormatVersion != DataFiles.CurrentFormatVersion)
            {
                report.AddError(fileName, $"formatVersion is {result.FormatVersion}, this build reads {DataFiles.CurrentFormatVersion}.");
                return null;
            }

            return result;
        }
    }
}
