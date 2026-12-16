using System.Collections.Generic;
using Game.Core.Data;

namespace Game.Core.Collection
{
    public enum DeckProblemCode
    {
        /// <summary>No Structure card: the player could never place a tower.</summary>
        NoStructure = 0,

        /// <summary>More cards of a type than the deck rules allow (Type set).</summary>
        TooMany = 1,

        /// <summary>The same card twice (CardId set).</summary>
        Duplicate = 2,

        /// <summary>A card id that does not exist (CardId set).</summary>
        UnknownCard = 3,
    }

    public readonly struct DeckProblem
    {
        public DeckProblem(DeckProblemCode code, CardType type, string cardId)
        {
            Code = code;
            Type = type;
            CardId = cardId;
        }

        public DeckProblemCode Code { get; }

        public CardType Type { get; }

        public string CardId { get; }

        public override string ToString()
        {
            switch (Code)
            {
                case DeckProblemCode.TooMany: return $"too many {Type} cards";
                case DeckProblemCode.Duplicate: return $"card '{CardId}' listed twice";
                case DeckProblemCode.UnknownCard: return $"card '{CardId}' does not exist";
                default: return "no Structure card";
            }
        }
    }

    /// <summary>
    /// What a deck may hold: each card at most once, at least one Structure, and per type at most the
    /// number in config.deck (8 Structures, 4 Upgrades, 3 Paths, 2 Abilities, 1 Mega).
    /// </summary>
    public static class DeckRules
    {
        public static readonly CardType[] AllTypes =
        {
            CardType.Structure, CardType.Upgrade, CardType.Path, CardType.Ability, CardType.Mega,
        };

        public static List<DeckProblem> Validate(IReadOnlyList<string> cardIds, GameData data)
        {
            var problems = new List<DeckProblem>();
            var seen = new HashSet<string>();
            var counts = new Dictionary<CardType, int>();
            foreach (var id in cardIds)
            {
                if (!seen.Add(id ?? string.Empty))
                {
                    problems.Add(new DeckProblem(DeckProblemCode.Duplicate, default, id));
                    continue;
                }

                if (string.IsNullOrEmpty(id) || !data.Cards.TryGetValue(id, out var card))
                {
                    problems.Add(new DeckProblem(DeckProblemCode.UnknownCard, default, id));
                    continue;
                }

                counts.TryGetValue(card.Type, out var count);
                counts[card.Type] = count + 1;
            }

            foreach (var type in AllTypes)
            {
                counts.TryGetValue(type, out var count);
                if (count > data.Config.Deck.MaxOf(type))
                {
                    problems.Add(new DeckProblem(DeckProblemCode.TooMany, type, null));
                }
            }

            if (!counts.ContainsKey(CardType.Structure))
            {
                problems.Add(new DeckProblem(DeckProblemCode.NoStructure, CardType.Structure, null));
            }

            return problems;
        }

        public static int CountOf(IReadOnlyList<string> cardIds, CardType type, GameData data)
        {
            var count = 0;
            foreach (var id in cardIds)
            {
                if (id != null && data.Cards.TryGetValue(id, out var card) && card.Type == type)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>True if the card is not in the deck yet and its type still has a free slot.</summary>
        public static bool CanAdd(IReadOnlyList<string> cardIds, CardDefinition card, GameData data)
        {
            if (card == null)
            {
                return false;
            }

            foreach (var id in cardIds)
            {
                if (id == card.Id)
                {
                    return false;
                }
            }

            return CountOf(cardIds, card.Type, data) < data.Config.Deck.MaxOf(card.Type);
        }
    }
}
