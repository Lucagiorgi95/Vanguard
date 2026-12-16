using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Save;

namespace Game.Core.Collection
{
    /// <summary>
    /// The player's progress over the save data: coins, card levels and fragments, decks, best stars.
    /// Every method keeps the data consistent with the game content (unknown cards are dropped on load).
    /// The caller writes the save after a change (see <see cref="SaveSerializer"/>).
    /// </summary>
    public sealed class PlayerProfile
    {
        private readonly GameData _game;

        public PlayerProfile(SaveData data, GameData game, string defaultDeckName)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            _game = game ?? throw new ArgumentNullException(nameof(game));
            Sanitize(defaultDeckName);
            Levels = new CardLevels(Data.CardLevels, game.Config.Collection);
        }

        public SaveData Data { get; }

        public CardLevels Levels { get; }

        public int Coins => Data.Coins;

        public IReadOnlyList<DeckData> Decks => Data.Decks;

        public int ActiveDeckIndex => Data.ActiveDeck;

        public DeckData ActiveDeck => Data.Decks[Data.ActiveDeck];

        public int MaxDecks => _game.Config.Deck.MaxDecks;

        public static PlayerProfile CreateNew(GameData game, string defaultDeckName)
        {
            var data = new SaveData { Coins = game.Config.Collection.StartingCoins };
            return new PlayerProfile(data, game, defaultDeckName);
        }

        public int LevelOf(string cardId)
        {
            return Levels.LevelOf(cardId);
        }

        public int FragmentsOf(string cardId)
        {
            return cardId != null && Data.Fragments.TryGetValue(cardId, out var count) ? count : 0;
        }

        public int StarsOf(string mapId)
        {
            return mapId != null && Data.MapStars.TryGetValue(mapId, out var stars) ? stars : 0;
        }

        /// <summary>The first map of a chapter is always open; the others open once the previous map is won (1+ star).</summary>
        public bool IsUnlocked(string mapId)
        {
            var previous = _game.PreviousMap(mapId);
            return _game.Maps.ContainsKey(mapId ?? string.Empty) && (previous == null || StarsOf(previous.Id) > 0);
        }

        /// <summary>Path cards have no level: they change the road, they have no strength to scale.</summary>
        public static bool HasLevels(CardDefinition card)
        {
            return card != null && card.Type != CardType.Path;
        }

        /// <summary>Price of the next level, or null at the maximum level (or for cards without levels).</summary>
        public LevelCost NextLevelCost(CardDefinition card)
        {
            if (!HasLevels(card))
            {
                return null;
            }

            var level = LevelOf(card.Id);
            var costs = _game.Config.Collection.LevelCosts;
            return level < _game.Config.Collection.MaxCardLevel && level - 1 < costs.Count ? costs[level - 1] : null;
        }

        public bool CanLevelUp(CardDefinition card)
        {
            var cost = NextLevelCost(card);
            return cost != null && Coins >= cost.Coins && FragmentsOf(card.Id) >= cost.Fragments;
        }

        public bool LevelUp(CardDefinition card)
        {
            if (!CanLevelUp(card))
            {
                return false;
            }

            var cost = NextLevelCost(card);
            Data.Coins -= cost.Coins;
            Data.Fragments[card.Id] = FragmentsOf(card.Id) - cost.Fragments;
            Data.CardLevels[card.Id] = LevelOf(card.Id) + 1;
            return true;
        }

        // ------------------------------------------------------------ decks

        public bool Contains(DeckData deck, string cardId)
        {
            return deck.Cards.Contains(cardId);
        }

        public bool CanAdd(DeckData deck, CardDefinition card)
        {
            return DeckRules.CanAdd(deck.Cards, card, _game);
        }

        public bool Add(DeckData deck, CardDefinition card)
        {
            if (!CanAdd(deck, card))
            {
                return false;
            }

            deck.Cards.Add(card.Id);
            return true;
        }

        public bool Remove(DeckData deck, string cardId)
        {
            return deck.Cards.Remove(cardId);
        }

        public List<DeckProblem> ProblemsOf(DeckData deck)
        {
            return DeckRules.Validate(deck.Cards, _game);
        }

        public bool IsPlayable(DeckData deck)
        {
            return ProblemsOf(deck).Count == 0;
        }

        /// <summary>A new deck with the starter cards, made active. Null when the profile already has maxDecks.</summary>
        public DeckData AddDeck(string name)
        {
            if (Data.Decks.Count >= MaxDecks)
            {
                return null;
            }

            var deck = new DeckData { Name = name, Cards = new List<string>(_game.Config.StarterDeck) };
            Data.Decks.Add(deck);
            Data.ActiveDeck = Data.Decks.Count - 1;
            return deck;
        }

        /// <summary>Deletes a deck; the last one cannot be deleted.</summary>
        public bool DeleteDeck(int index)
        {
            if (Data.Decks.Count <= 1 || index < 0 || index >= Data.Decks.Count)
            {
                return false;
            }

            Data.Decks.RemoveAt(index);
            Data.ActiveDeck = Math.Min(Data.ActiveDeck, Data.Decks.Count - 1);
            return true;
        }

        public void SetActiveDeck(int index)
        {
            if (index >= 0 && index < Data.Decks.Count)
            {
                Data.ActiveDeck = index;
            }
        }

        /// <summary>The cards of a deck, in deck order (unknown ids skipped).</summary>
        public List<CardDefinition> CardsOf(DeckData deck)
        {
            var cards = new List<CardDefinition>();
            foreach (var id in deck.Cards)
            {
                if (_game.Cards.TryGetValue(id, out var card))
                {
                    cards.Add(card);
                }
            }

            return cards;
        }

        // ------------------------------------------------------------ rewards

        public void ApplyRewards(BattleRewards rewards)
        {
            Data.Coins += rewards.Coins;
            foreach (var pair in rewards.Fragments)
            {
                Data.Fragments[pair.Key] = FragmentsOf(pair.Key) + pair.Value;
            }

            if (rewards.MapId != null && rewards.Stars > StarsOf(rewards.MapId))
            {
                Data.MapStars[rewards.MapId] = rewards.Stars;
            }
        }

        /// <summary>Repairs whatever a hand-edited or old save may contain.</summary>
        private void Sanitize(string defaultDeckName)
        {
            Data.Coins = Math.Max(0, Data.Coins);
            Data.CardLevels = KnownCards(Data.CardLevels, 1, _game.Config.Collection.MaxCardLevel);
            Data.Fragments = KnownCards(Data.Fragments, 0, int.MaxValue);
            Data.MapStars = Data.MapStars ?? new Dictionary<string, int>();
            var decks = new List<DeckData>();
            foreach (var deck in Data.Decks ?? new List<DeckData>())
            {
                if (deck == null)
                {
                    continue;
                }

                var cards = new List<string>();
                foreach (var id in deck.Cards ?? new List<string>())
                {
                    if (id != null && _game.Cards.ContainsKey(id) && !cards.Contains(id))
                    {
                        cards.Add(id);
                    }
                }

                decks.Add(new DeckData { Name = string.IsNullOrEmpty(deck.Name) ? defaultDeckName : deck.Name, Cards = cards });
                if (decks.Count == MaxDecks)
                {
                    break;
                }
            }

            if (decks.Count == 0)
            {
                decks.Add(new DeckData { Name = defaultDeckName, Cards = new List<string>(_game.Config.StarterDeck) });
            }

            Data.Decks = decks;
            Data.ActiveDeck = Math.Max(0, Math.Min(Data.ActiveDeck, decks.Count - 1));
        }

        private Dictionary<string, int> KnownCards(Dictionary<string, int> source, int min, int max)
        {
            var result = new Dictionary<string, int>();
            if (source == null)
            {
                return result;
            }

            foreach (var pair in source)
            {
                if (pair.Key != null && _game.Cards.ContainsKey(pair.Key))
                {
                    result[pair.Key] = Math.Max(min, Math.Min(max, pair.Value));
                }
            }

            return result;
        }
    }
}
