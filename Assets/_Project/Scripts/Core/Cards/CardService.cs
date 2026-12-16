using System;
using System.Collections.Generic;
using Game.Core.Collection;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Grid;
using Game.Core.Mathematics;
using Game.Core.Paths;
using Game.Core.Progression;
using Game.Core.Randomness;
using Game.Core.Towers;

namespace Game.Core.Cards
{
    public struct CardOfferOpened : IGameEvent
    {
        public IReadOnlyList<CardDefinition> Offer;
        public int RerollsLeft;

        /// <summary>Picks still waiting after this one (several level-ups at once).</summary>
        public int PicksQueued;

        public bool IsReroll;
    }

    public struct CardChosen : IGameEvent
    {
        public CardDefinition Card;
    }

    /// <summary>A Structure card started (Card set) or finished (Card null) waiting for a cell.</summary>
    public struct CardPlacementChanged : IGameEvent
    {
        public CardDefinition Card;
    }

    public struct CardPlayed : IGameEvent
    {
        public CardDefinition Card;

        /// <summary>The tower placed or raised; null for Path cards.</summary>
        public Tower Tower;

        /// <summary>True if the card raised an existing tower instead of placing a new one.</summary>
        public bool Upgraded;
    }

    public struct CardReserveChanged : IGameEvent
    {
        public IReadOnlyList<CardDefinition> Reserve;
    }

    public enum CardPlayResult
    {
        Invalid = 0,

        /// <summary>A new level-1 tower.</summary>
        Placed = 1,

        /// <summary>An existing tower of the same type gained a level (D12).</summary>
        Upgraded = 2,

        /// <summary>A Path card changed the road.</summary>
        PathBuilt = 3,
    }

    /// <summary>
    /// Level-up cards. Each level-up queues one pick; a pick shows an offer of distinct cards drawn
    /// from the deck, weighted by rarity. Cards are never consumed: the same card can come back.
    /// Upgrade cards apply at once; Structure cards then wait for a cell (or go to the reserve).
    /// While an offer is open or a card waits for a cell the battle is paused (<see cref="IsBlocking"/>).
    /// </summary>
    public sealed class CardService : IDisposable
    {
        private readonly GameData _data;
        private readonly CardRulesConfig _rules;
        private readonly IReadOnlyList<CardDefinition> _deck;
        private readonly IGameRandom _random;
        private readonly IEventBus _bus;
        private readonly UpgradeService _upgrades;
        private readonly BuildService _build;
        private readonly PathService _paths;
        private readonly CardLevels _levels;
        private readonly ExperienceService _experience;
        private readonly List<CardDefinition> _offer = new List<CardDefinition>();
        private readonly List<CardDefinition> _reserve = new List<CardDefinition>();
        private readonly List<CardDefinition> _candidates = new List<CardDefinition>();
        private readonly IDisposable _levelUpSubscription;

        public CardService(
            GameData data,
            IReadOnlyList<CardDefinition> deck,
            IGameRandom random,
            IEventBus bus,
            UpgradeService upgrades,
            BuildService build,
            PathService paths,
            CardLevels levels,
            ExperienceService experience)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _rules = data.Config.Cards;
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _upgrades = upgrades ?? throw new ArgumentNullException(nameof(upgrades));
            _build = build ?? throw new ArgumentNullException(nameof(build));
            _paths = paths ?? throw new ArgumentNullException(nameof(paths));
            _levels = levels ?? throw new ArgumentNullException(nameof(levels));
            _experience = experience ?? throw new ArgumentNullException(nameof(experience));
            RerollsLeft = _rules.RerollsPerBattle;
            _levelUpSubscription = bus.Subscribe<LeveledUp>(_ => GrantPicks(1));
        }

        public IReadOnlyList<CardDefinition> Deck => _deck;

        public IReadOnlyList<CardDefinition> CurrentOffer => _offer;

        public IReadOnlyList<CardDefinition> Reserve => _reserve;

        public int ReserveSlots => _rules.ReserveSlots;

        /// <summary>Picks earned but not shown yet.</summary>
        public int PicksQueued { get; private set; }

        public int RerollsLeft { get; private set; }

        /// <summary>The Structure or Path card waiting to be placed, or null.</summary>
        public CardDefinition PlacingCard { get; private set; }

        public bool HasOffer => _offer.Count > 0;

        public bool IsBlocking => HasOffer || PlacingCard != null;

        public bool CanStash => PlacingCard != null && _reserve.Count < _rules.ReserveSlots;

        /// <summary>True once the deck's Mega card was chosen (it is offered at most once per battle).</summary>
        public bool MegaTaken { get; private set; }

        public void GrantPicks(int count)
        {
            if (count <= 0)
            {
                return;
            }

            PicksQueued += count;
            OpenNextOffer();
        }

        public bool Reroll()
        {
            if (!HasOffer || RerollsLeft <= 0)
            {
                return false;
            }

            RerollsLeft--;
            DrawOffer();
            PublishOffer(true);
            return true;
        }

        /// <summary>Takes the card at <paramref name="index"/> of the current offer.</summary>
        public CardDefinition Choose(int index)
        {
            if (index < 0 || index >= _offer.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index), index, "No such card in the offer.");
            }

            var card = _offer[index];
            _offer.Clear();
            _bus.Publish(new CardChosen { Card = card });

            switch (card.Type)
            {
                case CardType.Upgrade:
                    _upgrades.Apply(card, _levels.PowerOf(card.Id));
                    OpenNextOffer();
                    break;
                default:
                    MegaTaken |= card.Type == CardType.Mega;
                    SetPlacingCard(card); // Structure, Mega and Path cards wait to be placed.
                    break;
            }

            return card;
        }

        /// <summary>What playing the waiting Structure card on <paramref name="cell"/> would do.</summary>
        public CardPlayResult CheckPlay(GridCoord cell)
        {
            if (!PlacesTower(PlacingCard))
            {
                return CardPlayResult.Invalid;
            }

            if (_build.TryGetTowerAt(cell, out var existing))
            {
                return CanUpgradeWithCard(existing, PlacingCard) ? CardPlayResult.Upgraded : CardPlayResult.Invalid;
            }

            return _build.CanPlace(cell) == PlacementResult.Ok ? CardPlayResult.Placed : CardPlayResult.Invalid;
        }

        public CardPlayResult Play(GridCoord cell)
        {
            var result = CheckPlay(cell);
            if (result == CardPlayResult.Invalid)
            {
                return result;
            }

            var card = PlacingCard;
            Tower tower;
            if (result == CardPlayResult.Upgraded)
            {
                _build.TryGetTowerAt(cell, out tower);
                _build.SetLevel(tower, tower.Level + 1);
            }
            else
            {
                tower = _build.Place(card.Tower, 1, cell);
            }

            _bus.Publish(new CardPlayed { Card = card, Tower = tower, Upgraded = result == CardPlayResult.Upgraded });
            SetPlacingCard(null);
            OpenNextOffer();
            return result;
        }

        /// <summary>Where the waiting Path card would go for the pointer (null if no Path card is waiting).</summary>
        public PathPlan PreviewPath(GridCoord hovered, Vec2 pointer)
        {
            return PlacingCard != null && PlacingCard.Type == CardType.Path ? _paths.Resolve(PlacingCard, hovered, pointer) : null;
        }

        /// <summary>Builds the waiting Path card as planned. False if the plan is not valid or is for another card.</summary>
        public bool PlayPath(PathPlan plan)
        {
            if (PlacingCard == null || plan == null || plan.Card != PlacingCard || !_paths.Apply(plan))
            {
                return false;
            }

            var card = PlacingCard;
            _bus.Publish(new CardPlayed { Card = card });
            SetPlacingCard(null);
            OpenNextOffer();
            return true;
        }

        /// <summary>Puts the waiting card in the reserve (D13). False if the reserve is full.</summary>
        public bool StashPlacingCard()
        {
            if (!CanStash)
            {
                return false;
            }

            _reserve.Add(PlacingCard);
            _bus.Publish(new CardReserveChanged { Reserve = _reserve });
            SetPlacingCard(null);
            OpenNextOffer();
            return true;
        }

        /// <summary>Takes a card out of the reserve to place it now. Only when nothing else is pending.</summary>
        public bool TakeFromReserve(int index)
        {
            if (IsBlocking || index < 0 || index >= _reserve.Count)
            {
                return false;
            }

            var card = _reserve[index];
            _reserve.RemoveAt(index);
            _bus.Publish(new CardReserveChanged { Reserve = _reserve });
            SetPlacingCard(card);
            return true;
        }

        /// <summary>Structure and Mega cards place towers.</summary>
        public static bool PlacesTower(CardDefinition card)
        {
            return card != null && (card.Type == CardType.Structure || card.Type == CardType.Mega);
        }

        public bool CanUpgradeWithCard(Tower tower, CardDefinition card)
        {
            return _rules.CardMergeMode == CardMergeMode.PlaceOrUpgrade
                   && card != null
                   && card.Type == CardType.Structure
                   && tower.Definition.Id == card.Tower
                   && tower.Level < tower.MaxLevel;
        }

        public void Dispose()
        {
            _levelUpSubscription.Dispose();
        }

        private void SetPlacingCard(CardDefinition card)
        {
            PlacingCard = card;
            _bus.Publish(new CardPlacementChanged { Card = card });
        }

        private void OpenNextOffer()
        {
            while (!IsBlocking && PicksQueued > 0)
            {
                PicksQueued--;
                DrawOffer();
                if (HasOffer)
                {
                    PublishOffer(false);
                }
            }
        }

        private void PublishOffer(bool isReroll)
        {
            _bus.Publish(new CardOfferOpened
            {
                Offer = _offer,
                RerollsLeft = RerollsLeft,
                PicksQueued = PicksQueued,
                IsReroll = isReroll,
            });
        }

        /// <summary>
        /// Weighted draw without replacement: no card appears twice in one offer.
        /// From megaGuaranteedLevel the Mega card (if still available) is always part of the offer.
        /// </summary>
        private void DrawOffer()
        {
            _offer.Clear();
            _candidates.Clear();
            CardDefinition guaranteed = null;
            foreach (var card in _deck)
            {
                if (!IsOfferable(card))
                {
                    continue;
                }

                if (card.Type == CardType.Mega && _experience.Level >= _rules.MegaGuaranteedLevel)
                {
                    guaranteed = card;
                }
                else if (WeightOf(card) > 0f)
                {
                    // Zero-weight rarities are never offered.
                    _candidates.Add(card);
                }
            }

            var drawn = guaranteed == null ? _rules.OfferSize : _rules.OfferSize - 1;
            while (_offer.Count < drawn && _candidates.Count > 0)
            {
                var total = 0f;
                foreach (var card in _candidates)
                {
                    total += WeightOf(card);
                }

                var roll = _random.NextFloat() * total;
                var chosen = _candidates.Count - 1;
                for (var i = 0; i < _candidates.Count; i++)
                {
                    roll -= WeightOf(_candidates[i]);
                    if (roll < 0f)
                    {
                        chosen = i;
                        break;
                    }
                }

                _offer.Add(_candidates[chosen]);
                _candidates.RemoveAt(chosen);
            }

            if (guaranteed != null)
            {
                _offer.Insert(_random.Next(_offer.Count + 1), guaranteed);
            }
        }

        private float WeightOf(CardDefinition card)
        {
            return card.Type == CardType.Mega ? _rules.MegaWeight : _rules.RarityWeights.For(card.Rarity);
        }

        private bool IsMegaOfferable(CardDefinition card)
        {
            return !MegaTaken && _experience.Level >= _rules.MegaMinLevel && _data.Towers.ContainsKey(card.Tower ?? string.Empty);
        }

        private bool IsOfferable(CardDefinition card)
        {
            switch (card.Type)
            {
                case CardType.Structure: return _data.Towers.ContainsKey(card.Tower);
                case CardType.Upgrade: return _upgrades.CanTake(card);
                case CardType.Path: return _paths.HasAnyPlacement(card); // Never offer a card that cannot be placed.
                case CardType.Mega: return IsMegaOfferable(card);
                default: return false; // Abilities are used with keys 1-2, never drawn.
            }
        }
    }
}
