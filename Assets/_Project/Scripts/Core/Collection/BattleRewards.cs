using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Data;
using Game.Core.Randomness;

namespace Game.Core.Collection
{
    /// <summary>What one battle gives: stars, coins and card fragments.</summary>
    public sealed class BattleRewards
    {
        public string MapId { get; set; }

        public bool Victory { get; set; }

        public int Stars { get; set; }

        public int Coins { get; set; }

        /// <summary>Card id → fragments won.</summary>
        public Dictionary<string, int> Fragments { get; } = new Dictionary<string, int>();
    }

    /// <summary>
    /// Rewards: a victory gives victoryCoins + coinsPerStar × stars and fragmentsPerVictory fragments, split
    /// between fragmentCards random cards of the deck (cards with levels only); a defeat gives defeatCoins.
    /// Stars count the starHpThresholds reached by the base HP left (fraction of the maximum).
    /// </summary>
    public static class RewardCalculator
    {
        public static int StarsFor(bool victory, int baseHp, int baseMaxHp, RewardsConfig config)
        {
            if (!victory || baseMaxHp <= 0)
            {
                return 0;
            }

            var fraction = (float)baseHp / baseMaxHp;
            var stars = 0;
            foreach (var threshold in config.StarHpThresholds)
            {
                if (fraction >= threshold)
                {
                    stars++;
                }
            }

            return stars;
        }

        public static BattleRewards Compute(
            BattleOutcome outcome,
            int baseHp,
            int baseMaxHp,
            string mapId,
            IReadOnlyList<CardDefinition> deck,
            RewardsConfig config,
            IGameRandom random)
        {
            var victory = outcome == BattleOutcome.Victory;
            var rewards = new BattleRewards
            {
                MapId = mapId,
                Victory = victory,
                Stars = StarsFor(victory, baseHp, baseMaxHp, config),
            };

            if (!victory)
            {
                rewards.Coins = config.DefeatCoins;
                return rewards;
            }

            rewards.Coins = config.VictoryCoins + config.CoinsPerStar * rewards.Stars;
            var pool = new List<CardDefinition>();
            foreach (var card in deck)
            {
                if (PlayerProfile.HasLevels(card))
                {
                    pool.Add(card);
                }
            }

            var picks = Math.Min(config.FragmentCards, pool.Count);
            if (picks == 0 || config.FragmentsPerVictory <= 0)
            {
                return rewards;
            }

            var share = config.FragmentsPerVictory / picks;
            var remainder = config.FragmentsPerVictory % picks;
            for (var i = 0; i < picks; i++)
            {
                var index = random.Next(pool.Count);
                var amount = share + (i < remainder ? 1 : 0);
                if (amount > 0)
                {
                    rewards.Fragments[pool[index].Id] = amount;
                }

                pool.RemoveAt(index);
            }

            return rewards;
        }
    }
}
