using System.Collections.Generic;

namespace Game.Core.Save
{
    /// <summary>
    /// Everything the game remembers between sessions, written as JSON (save.json).
    /// Bump <see cref="CurrentVersion"/> whenever the shape changes and add a migration to <see cref="SaveMigrations"/>.
    /// </summary>
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int FormatVersion { get; set; } = CurrentVersion;

        public int Coins { get; set; }

        /// <summary>Card id → permanent level (missing = 1).</summary>
        public Dictionary<string, int> CardLevels { get; set; } = new Dictionary<string, int>();

        /// <summary>Card id → fragments owned, spent on level-ups.</summary>
        public Dictionary<string, int> Fragments { get; set; } = new Dictionary<string, int>();

        public List<DeckData> Decks { get; set; } = new List<DeckData>();

        public int ActiveDeck { get; set; }

        /// <summary>Map id → best stars (0-3).</summary>
        public Dictionary<string, int> MapStars { get; set; } = new Dictionary<string, int>();
    }

    public sealed class DeckData
    {
        public string Name { get; set; }

        public List<string> Cards { get; set; } = new List<string>();
    }
}
