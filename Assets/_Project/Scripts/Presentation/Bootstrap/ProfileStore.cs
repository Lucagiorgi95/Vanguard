using System;
using System.Globalization;
using System.IO;
using Game.Core.Collection;
using Game.Core.Data;
using Game.Core.Save;
using UnityEngine;

namespace Game.Presentation.Bootstrap
{
    /// <summary>
    /// Reads and writes the player profile (save.json in Application.persistentDataPath, or the file given
    /// with -savePath for automated runs). Writes go to a temporary file first and then replace the save,
    /// so a crash mid-write never leaves a half-written file. A broken save is kept aside as
    /// save.corrupt-&lt;time&gt;.json and a new profile starts; a save from a newer build is never overwritten.
    /// </summary>
    public sealed class ProfileStore
    {
        public const string SavePathArgument = "-savePath";

        private const string FileName = "save.json";
        private const string TempSuffix = ".tmp";
        private const string CorruptInfix = ".corrupt-";
        private const string BackupInfix = ".v";
        private const string TimestampFormat = "yyyyMMdd-HHmmss";

        private readonly SaveSerializer _serializer = new SaveSerializer();
        private readonly string _path;
        private bool _readOnly;

        public ProfileStore()
        {
            _path = DevCommandLine.TryGetValue(SavePathArgument, out var custom) && !string.IsNullOrEmpty(custom)
                ? custom
                : Path.Combine(Application.persistentDataPath, FileName);
        }

        public string FilePath => _path;

        public PlayerProfile Load(GameData game, string defaultDeckName)
        {
            if (!File.Exists(_path))
            {
                Debug.Log($"[Save] No save at {_path}: new profile.");
                var fresh = PlayerProfile.CreateNew(game, defaultDeckName);
                Save(fresh);
                return fresh;
            }

            string json;
            try
            {
                json = File.ReadAllText(_path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"[Save] Cannot read {_path}: {e.Message}. Playing with a new profile that will not be saved.");
                _readOnly = true;
                return PlayerProfile.CreateNew(game, defaultDeckName);
            }

            var status = _serializer.Deserialize(json, out var data, out var error);
            switch (status)
            {
                case SaveLoadStatus.Ok:
                    Debug.Log($"[Save] Loaded {_path}.");
                    return new PlayerProfile(data, game, defaultDeckName);
                case SaveLoadStatus.Migrated:
                    Backup(BackupInfix + VersionOf(json));
                    var migrated = new PlayerProfile(data, game, defaultDeckName);
                    Save(migrated);
                    Debug.Log($"[Save] Migrated {_path} to format {SaveData.CurrentVersion}.");
                    return migrated;
                case SaveLoadStatus.TooNew:
                    Debug.LogError($"[Save] {error} The file is left untouched; this session will not be saved.");
                    _readOnly = true;
                    return PlayerProfile.CreateNew(game, defaultDeckName);
                default:
                    var kept = Backup(CorruptInfix + DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture));
                    Debug.LogError($"[Save] {_path} is damaged ({error}). Kept as {kept}; starting a new profile.");
                    var restarted = PlayerProfile.CreateNew(game, defaultDeckName);
                    Save(restarted);
                    return restarted;
            }
        }

        public void Save(PlayerProfile profile)
        {
            if (_readOnly)
            {
                return;
            }

            var temp = _path + TempSuffix;
            try
            {
                var directory = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(temp, _serializer.Serialize(profile.Data));
                if (File.Exists(_path))
                {
                    File.Replace(temp, _path, null);
                }
                else
                {
                    File.Move(temp, _path);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"[Save] Cannot write {_path}: {e.Message}");
            }
        }

        /// <summary>Copies the current file next to it with <paramref name="infix"/> before the extension.</summary>
        private string Backup(string infix)
        {
            var target = Path.Combine(
                Path.GetDirectoryName(_path) ?? string.Empty,
                string.Format(CultureInfo.InvariantCulture, "{0}{1}{2}", Path.GetFileNameWithoutExtension(_path), infix, Path.GetExtension(_path)));
            try
            {
                File.Copy(_path, target, true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogError($"[Save] Cannot back up {_path}: {e.Message}");
            }

            return target;
        }

        private static string VersionOf(string json)
        {
            var parsed = Newtonsoft.Json.Linq.JObject.Parse(json);
            return parsed.Value<int>("formatVersion").ToString(CultureInfo.InvariantCulture);
        }
    }
}
