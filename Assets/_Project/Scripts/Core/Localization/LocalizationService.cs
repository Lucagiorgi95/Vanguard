using System.Collections.Generic;
using System.Globalization;
using Game.Core.Diagnostics;

namespace Game.Core.Localization
{
    /// <summary>
    /// UI strings from strings_it.json. A missing key is shown as #key# (visible in game)
    /// and logged once, so it never crashes the UI.
    /// </summary>
    public sealed class LocalizationService
    {
        private readonly IReadOnlyDictionary<string, string> _strings;
        private readonly IGameLogger _logger;
        private readonly HashSet<string> _reportedMissing = new HashSet<string>();
        private readonly CultureInfo _culture;

        public LocalizationService(IReadOnlyDictionary<string, string> strings, IGameLogger logger, string cultureName = "it-IT")
        {
            _strings = strings ?? new Dictionary<string, string>();
            _logger = logger ?? new NullGameLogger();
            _culture = CultureInfo.GetCultureInfo(cultureName);
        }

        public bool Has(string key)
        {
            return key != null && _strings.ContainsKey(key);
        }

        public string Get(string key)
        {
            if (key != null && _strings.TryGetValue(key, out var value))
            {
                return value;
            }

            if (_reportedMissing.Add(key ?? string.Empty))
            {
                _logger.Warning($"[Localization] Missing string '{key}'.");
            }

            return $"#{key}#";
        }

        /// <summary>string.Format with the game culture (Italian number formatting).</summary>
        public string Format(string key, params object[] args)
        {
            var pattern = Get(key);
            try
            {
                return string.Format(_culture, pattern, args);
            }
            catch (System.FormatException)
            {
                // A typo in strings_it.json (e.g. "{1" or a missing argument) must not break the UI.
                _logger.Error($"[Localization] String '{key}' has an invalid format: \"{pattern}\".");
                return pattern;
            }
        }
    }
}
