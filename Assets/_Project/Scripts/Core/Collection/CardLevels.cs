using System;
using System.Collections.Generic;
using Game.Core.Data;

namespace Game.Core.Collection
{
    /// <summary>
    /// Permanent card levels seen by a battle. A card's power is 1 + powerPerLevel × (level − 1): it multiplies
    /// tower damage (Structure, Mega), the bonus of Upgrade cards and the strength of abilities.
    /// Cards without a stored level are level 1.
    /// </summary>
    public sealed class CardLevels
    {
        private readonly IReadOnlyDictionary<string, int> _levels;
        private readonly CollectionConfig _config;

        public CardLevels(IReadOnlyDictionary<string, int> levels, CollectionConfig config)
        {
            _levels = levels ?? new Dictionary<string, int>();
            _config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public int LevelOf(string cardId)
        {
            if (cardId == null || !_levels.TryGetValue(cardId, out var level))
            {
                return 1;
            }

            return Math.Max(1, Math.Min(_config.MaxCardLevel, level));
        }

        public float PowerOf(string cardId)
        {
            return 1f + _config.PowerPerLevel * (LevelOf(cardId) - 1);
        }
    }
}
