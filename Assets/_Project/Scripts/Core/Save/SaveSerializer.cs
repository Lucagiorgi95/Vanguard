using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.Core.Save
{
    public enum SaveLoadStatus
    {
        /// <summary>Read as is.</summary>
        Ok = 0,

        /// <summary>Read after upgrading it from an older format.</summary>
        Migrated = 1,

        /// <summary>Not JSON, wrong shape, or an old version with no migration path.</summary>
        Corrupt = 2,

        /// <summary>Written by a newer build: never overwrite it.</summary>
        TooNew = 3,
    }

    /// <summary>Upgrades a save from <see cref="FromVersion"/> to FromVersion + 1, working on the raw JSON.</summary>
    public sealed class SaveMigration
    {
        public SaveMigration(int fromVersion, Func<JObject, JObject> apply)
        {
            FromVersion = fromVersion;
            Apply = apply ?? throw new ArgumentNullException(nameof(apply));
        }

        public int FromVersion { get; }

        public Func<JObject, JObject> Apply { get; }
    }

    /// <summary>The migrations of the shipped save format, oldest first. Version 1 is the first format.</summary>
    public static class SaveMigrations
    {
        public static readonly IReadOnlyList<SaveMigration> All = Array.Empty<SaveMigration>();
    }

    /// <summary>
    /// JSON (de)serialisation of <see cref="SaveData"/> with format versioning: older saves go through the
    /// migrations one version at a time, newer saves are refused so they are not lost.
    /// </summary>
    public sealed class SaveSerializer
    {
        private const string VersionKey = "formatVersion";

        private readonly IReadOnlyList<SaveMigration> _migrations;
        private readonly int _currentVersion;
        private readonly JsonSerializerSettings _settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            ContractResolver = new Newtonsoft.Json.Serialization.DefaultContractResolver
            {
                NamingStrategy = new Newtonsoft.Json.Serialization.CamelCaseNamingStrategy
                {
                    ProcessDictionaryKeys = false,
                },
            },
        };

        public SaveSerializer()
            : this(SaveMigrations.All, SaveData.CurrentVersion)
        {
        }

        /// <summary>For tests: custom migrations and current version.</summary>
        public SaveSerializer(IReadOnlyList<SaveMigration> migrations, int currentVersion)
        {
            _migrations = migrations ?? throw new ArgumentNullException(nameof(migrations));
            _currentVersion = currentVersion;
        }

        public string Serialize(SaveData data)
        {
            data.FormatVersion = _currentVersion;
            return JsonConvert.SerializeObject(data, _settings);
        }

        public SaveLoadStatus Deserialize(string json, out SaveData data, out string error)
        {
            data = null;
            error = null;
            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException e)
            {
                error = e.Message;
                return SaveLoadStatus.Corrupt;
            }

            if (!(root[VersionKey] is JValue versionToken) || versionToken.Type != JTokenType.Integer)
            {
                error = $"'{VersionKey}' is missing.";
                return SaveLoadStatus.Corrupt;
            }

            var version = versionToken.Value<int>();
            if (version > _currentVersion)
            {
                error = $"save version {version} is newer than this build ({_currentVersion}).";
                return SaveLoadStatus.TooNew;
            }

            var migrated = false;
            while (version < _currentVersion)
            {
                var migration = Find(version);
                if (migration == null)
                {
                    error = $"no migration from save version {version}.";
                    return SaveLoadStatus.Corrupt;
                }

                root = migration.Apply(root);
                version++;
                root[VersionKey] = version;
                migrated = true;
            }

            try
            {
                data = root.ToObject<SaveData>(JsonSerializer.Create(_settings));
            }
            catch (JsonException e)
            {
                error = e.Message;
                return SaveLoadStatus.Corrupt;
            }

            if (data == null)
            {
                error = "empty save.";
                return SaveLoadStatus.Corrupt;
            }

            return migrated ? SaveLoadStatus.Migrated : SaveLoadStatus.Ok;
        }

        private SaveMigration Find(int fromVersion)
        {
            foreach (var migration in _migrations)
            {
                if (migration.FromVersion == fromVersion)
                {
                    return migration;
                }
            }

            return null;
        }
    }
}
