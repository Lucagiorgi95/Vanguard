using System.Collections.Generic;
using System.Text;
using Game.Core.Collection;
using Game.Core.Data;
using Game.Core.Localization;
using Game.Core.Save;
using Game.Presentation;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Decks and collection. Top: deck tabs (the selected one is the active deck, used in battle), new and delete.
    /// Left: every card of the game as a tile (level, "in deck" mark). Right: the deck's slots per type and whether
    /// it can be played, then the selected card with its level, fragments, level-up and add/remove buttons.
    /// Every change is saved at once. Deleting a deck asks for a second click.
    /// </summary>
    public sealed class DeckBuilderView : MonoBehaviour
    {
        private const string CoinsKey = "deckbuilder.coins";
        private const string NewDeckNameKey = "deck.newName";
        private const string DeleteKey = "deckbuilder.deleteDeck";
        private const string ConfirmDeleteKey = "deckbuilder.confirmDelete";
        private const string CountKey = "deckbuilder.count";
        private const string ValidKey = "deckbuilder.valid";
        private const string NoStructureKey = "deckbuilder.problem.noStructure";
        private const string TooManyKey = "deckbuilder.problem.tooMany";
        private const string OtherProblemKey = "deckbuilder.problem.other";
        private const string TileLevelKey = "deckbuilder.tileLevel";
        private const string LevelKey = "deckbuilder.level";
        private const string NoLevelsKey = "deckbuilder.noLevels";
        private const string FragmentsKey = "deckbuilder.fragments";
        private const string PowerKey = "deckbuilder.power";
        private const string UpgradeKey = "deckbuilder.upgrade";
        private const string MaxLevelKey = "deckbuilder.levelMax";
        private const string AddKey = "deckbuilder.add";
        private const string RemoveKey = "deckbuilder.remove";
        private const string SlotsFullKey = "deckbuilder.slotsFull";
        private const string SelectHintKey = "deckbuilder.selectHint";

        [SerializeField]
        private TMP_Text coinsLabel;

        [SerializeField]
        private Button backButton;

        [Header("Decks")]
        [SerializeField]
        [Tooltip("Inactive tab cloned once per deck.")]
        private Button deckTabTemplate;

        [SerializeField]
        private Button newDeckButton;

        [SerializeField]
        private Button deleteDeckButton;

        [SerializeField]
        private TMP_Text deleteDeckLabel;

        [SerializeField]
        private TMP_Text countsLabel;

        [SerializeField]
        private TMP_Text statusLabel;

        [SerializeField]
        private Color activeTabColor = new Color(0.93f, 0.76f, 0.30f);

        [SerializeField]
        private Color tabColor = new Color(0.85f, 0.87f, 0.9f);

        [SerializeField]
        private Color validColor = new Color(0.45f, 0.90f, 0.55f);

        [SerializeField]
        private Color invalidColor = new Color(1f, 0.45f, 0.4f);

        [Header("Collection")]
        [SerializeField]
        [Tooltip("Inactive tile cloned once per card, under the grid.")]
        private CardTileView tileTemplate;

        [Header("Selected card")]
        [SerializeField]
        private CardView detailCard;

        [SerializeField]
        private TMP_Text levelLabel;

        [SerializeField]
        private TMP_Text fragmentsLabel;

        [SerializeField]
        private Button upgradeButton;

        [SerializeField]
        private TMP_Text upgradeLabel;

        [SerializeField]
        private Button toggleButton;

        [SerializeField]
        private TMP_Text toggleLabel;

        private readonly List<CardTileView> _tiles = new List<CardTileView>();
        private readonly List<Button> _tabs = new List<Button>();
        private GameRoot _root;
        private PlayerProfile _profile;
        private CardDefinition _selected;
        private bool _confirmingDelete;

        private LocalizationService Strings => _root.Strings;

        private DeckData Deck => _profile.ActiveDeck;

        private void Start()
        {
            _root = GameRoot.FindOrCreate();
            _profile = _root.Profile;
            if (_profile == null)
            {
                Debug.LogError("[DeckBuilder] No profile: game data has errors (see [Data] messages).");
                enabled = false;
                return;
            }

            backButton.onClick.AddListener(Back);
            newDeckButton.onClick.AddListener(NewDeck);
            deleteDeckButton.onClick.AddListener(DeleteDeck);
            upgradeButton.onClick.AddListener(LevelUpSelected);
            toggleButton.onClick.AddListener(ToggleSelected);
            deckTabTemplate.gameObject.SetActive(false);
            tileTemplate.gameObject.SetActive(false);
            BuildTiles();
            Refresh();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Back();
            }
        }

        private void OnDestroy()
        {
            if (_profile == null)
            {
                return;
            }

            backButton.onClick.RemoveListener(Back);
            newDeckButton.onClick.RemoveListener(NewDeck);
            deleteDeckButton.onClick.RemoveListener(DeleteDeck);
            upgradeButton.onClick.RemoveListener(LevelUpSelected);
            toggleButton.onClick.RemoveListener(ToggleSelected);
        }

        /// <summary>Tiles in type order (structures first), then rarity, then name.</summary>
        private void BuildTiles()
        {
            var cards = new List<CardDefinition>(_root.Data.Cards.Values);
            cards.Sort((a, b) =>
            {
                var byType = TypeOrder(a.Type).CompareTo(TypeOrder(b.Type));
                if (byType != 0)
                {
                    return byType;
                }

                var byRarity = a.Rarity.CompareTo(b.Rarity);
                return byRarity != 0 ? byRarity : string.CompareOrdinal(Strings.Get(a.NameKey), Strings.Get(b.NameKey));
            });

            var parent = tileTemplate.transform.parent;
            foreach (var card in cards)
            {
                var tile = Instantiate(tileTemplate, parent);
                tile.name = card.Id;
                tile.Bind(card, Strings.Get(card.NameKey), detailCard.TypeColor(card.Type), detailCard.RarityColor(card.Rarity));
                var chosen = card;
                tile.Button.onClick.AddListener(() => Select(chosen));
                _tiles.Add(tile);
            }

            if (cards.Count > 0)
            {
                _selected = cards[0];
            }
        }

        private static int TypeOrder(CardType type)
        {
            switch (type)
            {
                case CardType.Mega: return 1;
                case CardType.Upgrade: return 2;
                case CardType.Path: return 3;
                case CardType.Ability: return 4;
                default: return 0;
            }
        }

        private void Select(CardDefinition card)
        {
            _selected = card;
            _confirmingDelete = false;
            Refresh();
        }

        private void Refresh()
        {
            coinsLabel.text = Strings.Format(CoinsKey, _profile.Coins);
            RefreshTabs();
            RefreshDeckSummary();
            foreach (var tile in _tiles)
            {
                var card = tile.Card;
                var info = PlayerProfile.HasLevels(card) ? Strings.Format(TileLevelKey, _profile.LevelOf(card.Id)) : string.Empty;
                tile.Refresh(info, _profile.Contains(Deck, card.Id), card == _selected);
            }

            RefreshDetail();
        }

        private void RefreshTabs()
        {
            while (_tabs.Count < _profile.Decks.Count)
            {
                var tab = Instantiate(deckTabTemplate, deckTabTemplate.transform.parent);
                var index = _tabs.Count;
                tab.onClick.AddListener(() => SelectDeck(index));
                _tabs.Add(tab);
            }

            for (var i = 0; i < _tabs.Count; i++)
            {
                var used = i < _profile.Decks.Count;
                _tabs[i].gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                _tabs[i].GetComponentInChildren<TMP_Text>().text = _profile.Decks[i].Name;
                _tabs[i].GetComponent<Image>().color = i == _profile.ActiveDeckIndex ? activeTabColor : tabColor;
            }

            // The new/delete buttons stay after the tabs.
            newDeckButton.transform.SetAsLastSibling();
            deleteDeckButton.transform.SetAsLastSibling();
            newDeckButton.interactable = _profile.Decks.Count < _profile.MaxDecks;
            deleteDeckButton.interactable = _profile.Decks.Count > 1;
            deleteDeckLabel.text = Strings.Get(_confirmingDelete ? ConfirmDeleteKey : DeleteKey);
        }

        private void RefreshDeckSummary()
        {
            var rules = _root.Data.Config.Deck;
            var counts = new StringBuilder();
            foreach (var type in DeckRules.AllTypes)
            {
                if (counts.Length > 0)
                {
                    counts.Append('\n');
                }

                counts.Append(Strings.Format(CountKey, Strings.Get(CardView.TypeKey(type)), DeckRules.CountOf(Deck.Cards, type, _root.Data), rules.MaxOf(type)));
            }

            countsLabel.text = counts.ToString();
            var problems = _profile.ProblemsOf(Deck);
            statusLabel.text = problems.Count == 0 ? Strings.Get(ValidKey) : Describe(problems[0]);
            statusLabel.color = problems.Count == 0 ? validColor : invalidColor;
        }

        private string Describe(DeckProblem problem)
        {
            switch (problem.Code)
            {
                case DeckProblemCode.NoStructure: return Strings.Get(NoStructureKey);
                case DeckProblemCode.TooMany: return Strings.Format(TooManyKey, Strings.Get(CardView.TypeKey(problem.Type)));
                default: return Strings.Get(OtherProblemKey);
            }
        }

        private void RefreshDetail()
        {
            if (_selected == null)
            {
                detailCard.Hide();
                levelLabel.text = Strings.Get(SelectHintKey);
                fragmentsLabel.text = string.Empty;
                upgradeButton.gameObject.SetActive(false);
                toggleButton.gameObject.SetActive(false);
                return;
            }

            var card = _selected;
            var hasLevels = PlayerProfile.HasLevels(card);
            var power = _profile.Levels.PowerOf(card.Id);
            detailCard.Show(card, Strings, hasLevels ? Strings.Format(PowerKey, power) : string.Empty, power);

            var maxLevel = _root.Data.Config.Collection.MaxCardLevel;
            levelLabel.text = hasLevels ? Strings.Format(LevelKey, _profile.LevelOf(card.Id), maxLevel) : Strings.Get(NoLevelsKey);
            fragmentsLabel.text = hasLevels ? Strings.Format(FragmentsKey, _profile.FragmentsOf(card.Id)) : string.Empty;

            var cost = _profile.NextLevelCost(card);
            upgradeButton.gameObject.SetActive(hasLevels);
            upgradeButton.interactable = _profile.CanLevelUp(card);
            upgradeLabel.text = cost != null ? Strings.Format(UpgradeKey, cost.Coins, cost.Fragments) : Strings.Get(MaxLevelKey);

            var inDeck = _profile.Contains(Deck, card.Id);
            toggleButton.gameObject.SetActive(true);
            toggleButton.interactable = inDeck || _profile.CanAdd(Deck, card);
            toggleLabel.text = inDeck
                ? Strings.Get(RemoveKey)
                : _profile.CanAdd(Deck, card) ? Strings.Get(AddKey) : Strings.Format(SlotsFullKey, Strings.Get(CardView.TypeKey(card.Type)));
        }

        private void SelectDeck(int index)
        {
            _profile.SetActiveDeck(index);
            _confirmingDelete = false;
            SaveAndRefresh();
        }

        private void NewDeck()
        {
            _confirmingDelete = false;
            if (_profile.AddDeck(Strings.Format(NewDeckNameKey, _profile.Decks.Count + 1)) != null)
            {
                SaveAndRefresh();
            }
        }

        private void DeleteDeck()
        {
            if (!_confirmingDelete)
            {
                _confirmingDelete = true;
                Refresh();
                return;
            }

            _confirmingDelete = false;
            _profile.DeleteDeck(_profile.ActiveDeckIndex);
            SaveAndRefresh();
        }

        private void LevelUpSelected()
        {
            if (_selected != null && _profile.LevelUp(_selected))
            {
                SaveAndRefresh();
            }
        }

        private void ToggleSelected()
        {
            if (_selected == null)
            {
                return;
            }

            var changed = _profile.Contains(Deck, _selected.Id)
                ? _profile.Remove(Deck, _selected.Id)
                : _profile.Add(Deck, _selected);
            if (changed)
            {
                SaveAndRefresh();
            }
        }

        private void SaveAndRefresh()
        {
            _root.SaveProfile();
            Refresh();
        }

        private static void Back()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
        }
    }
}
