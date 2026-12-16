using System;
using Game.Core.Battle;
using Game.Core.Cards;
using Game.Core.Data;
using Game.Presentation.Battle;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Level-up overlay: the offered cards, the reroll button and how many picks are still queued.
    /// Cards pop in one after the other (unscaled time: the battle is paused meanwhile).
    /// </summary>
    public sealed class CardDraftView : MonoBehaviour
    {
        private const string TitleKey = "draft.title";
        private const string TitleStartKey = "draft.titleStart";
        private const string QueuedKey = "draft.queued";
        private const string RerollKey = "draft.reroll";
        private const string StacksKey = "draft.stacks";
        private const string TowerLevelKey = "card.towerLevelUp";

        [SerializeField]
        private BattleBootstrap battle;

        [SerializeField]
        private GameObject root;

        [SerializeField]
        private TMP_Text titleLabel;

        [SerializeField]
        private TMP_Text queuedLabel;

        [SerializeField]
        private Button rerollButton;

        [SerializeField]
        private TMP_Text rerollLabel;

        [SerializeField]
        private CardView[] cards = Array.Empty<CardView>();

        [Header("Colours")]
        [SerializeField]
        private Color commonColor = new Color(0.75f, 0.78f, 0.82f);

        [SerializeField]
        private Color rareColor = new Color(0.30f, 0.60f, 1f);

        [SerializeField]
        private Color epicColor = new Color(0.72f, 0.40f, 0.95f);

        [SerializeField]
        private Color legendaryColor = new Color(1f, 0.70f, 0.20f);

        [SerializeField]
        private Color structureColor = new Color(0.95f, 0.75f, 0.35f);

        [SerializeField]
        private Color upgradeColor = new Color(0.45f, 0.90f, 0.55f);

        [SerializeField]
        private Color pathColor = new Color(0.35f, 0.85f, 0.85f);

        [Header("Animation")]
        [SerializeField]
        private float appearDuration = 0.22f;

        [SerializeField]
        private float appearStagger = 0.07f;

        [SerializeField]
        private float appearStartScale = 0.6f;

        private GameRoot _root;
        private IDisposable[] _subscriptions;
        private float _animationTime = -1f;

        private void OnEnable()
        {
            _root = GameRoot.FindOrCreate();
            SetVisible(false);
            _subscriptions = new[]
            {
                _root.Events.Subscribe<CardOfferOpened>(OnOfferOpened),
                _root.Events.Subscribe<CardChosen>(_ => SetVisible(false)),
                _root.Events.Subscribe<BattleEnded>(_ => SetVisible(false)),
            };

            for (var i = 0; i < cards.Length; i++)
            {
                var index = i;
                cards[i].Button.onClick.AddListener(() => Choose(index));
            }

            if (rerollButton != null)
            {
                rerollButton.onClick.AddListener(Reroll);
            }
        }

        private void OnDisable()
        {
            if (_subscriptions != null)
            {
                foreach (var subscription in _subscriptions)
                {
                    subscription.Dispose();
                }

                _subscriptions = null;
            }

            foreach (var card in cards)
            {
                card.Button.onClick.RemoveAllListeners();
            }

            if (rerollButton != null)
            {
                rerollButton.onClick.RemoveListener(Reroll);
            }
        }

        private void Update()
        {
            if (_animationTime < 0f)
            {
                return;
            }

            _animationTime += Time.unscaledDeltaTime;
            var done = true;
            for (var i = 0; i < cards.Length; i++)
            {
                var t = Mathf.Clamp01((_animationTime - i * appearStagger) / appearDuration);
                done &= t >= 1f;
                var eased = 1f - (1f - t) * (1f - t) * (1f - t);
                cards[i].transform.localScale = Vector3.one * Mathf.LerpUnclamped(appearStartScale, 1f, eased);
            }

            if (done)
            {
                _animationTime = -1f;
            }
        }

        private void OnOfferOpened(CardOfferOpened e)
        {
            var session = battle != null ? battle.Session : null;
            if (session == null)
            {
                return;
            }

            var strings = _root.Strings;
            var level = session.Experience.Level;
            titleLabel.text = level <= 1 ? strings.Get(TitleStartKey) : strings.Format(TitleKey, level);
            queuedLabel.text = e.PicksQueued > 0 ? strings.Format(QueuedKey, e.PicksQueued) : string.Empty;
            rerollLabel.text = strings.Format(RerollKey, e.RerollsLeft);
            rerollButton.interactable = e.RerollsLeft > 0;

            for (var i = 0; i < cards.Length; i++)
            {
                if (i >= e.Offer.Count)
                {
                    cards[i].Hide();
                    continue;
                }

                var card = e.Offer[i];
                cards[i].Show(card, strings, Footer(session, card), RarityColor(card.Rarity), TypeColor(card.Type));
                cards[i].transform.localScale = Vector3.one * appearStartScale;
            }

            _animationTime = 0f;
            SetVisible(true);
        }

        private string Footer(BattleSession session, CardDefinition card)
        {
            var strings = _root.Strings;
            if (card.Type == CardType.Upgrade && card.MaxStacks > 0)
            {
                return strings.Format(StacksKey, session.Upgrades.StacksOf(card.Id), card.MaxStacks);
            }

            if (card.Type == CardType.Path && card.MaxStacks > 0)
            {
                return strings.Format(StacksKey, session.Paths.PlaysOf(card), card.MaxStacks);
            }

            if (card.Type == CardType.Structure)
            {
                var best = 0;
                foreach (var tower in session.Build.Towers)
                {
                    if (tower.Definition.Id == card.Tower)
                    {
                        best = Math.Max(best, tower.Level);
                    }
                }

                return best > 0 ? strings.Format(TowerLevelKey, best) : string.Empty;
            }

            return string.Empty;
        }

        private Color RarityColor(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare: return rareColor;
                case CardRarity.Epic: return epicColor;
                case CardRarity.Legendary: return legendaryColor;
                default: return commonColor;
            }
        }

        private Color TypeColor(CardType type)
        {
            switch (type)
            {
                case CardType.Upgrade: return upgradeColor;
                case CardType.Path: return pathColor;
                default: return structureColor;
            }
        }

        private void Choose(int index)
        {
            if (battle != null && battle.Session != null && battle.Session.Cards.HasOffer && _animationTime < 0f)
            {
                battle.Session.Cards.Choose(index);
            }
        }

        private void Reroll()
        {
            if (battle != null && battle.Session != null)
            {
                battle.Session.Cards.Reroll();
            }
        }

        private void SetVisible(bool visible)
        {
            if (root != null)
            {
                root.SetActive(visible);
            }
        }
    }
}
