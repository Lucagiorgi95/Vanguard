using System.Collections.Generic;
using Game.Presentation;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Chapter screen: one tile per map of each chapter, with the best stars. A map is open once the
    /// previous one has at least one star; clicking an open map starts the battle on it.
    /// The tile template is cloned at runtime (one per map) and hidden.
    /// </summary>
    public sealed class ChapterSelectView : MonoBehaviour
    {
        private const string StarsKey = "chapters.stars";
        private const string LockedKey = "chapters.locked";
        private const string WavesKey = "chapters.waves";
        private const string DeckKey = "menu.activeDeck";
        private const int MaxStars = 3;

        [SerializeField]
        private TMP_Text chapterLabel;

        [SerializeField]
        private TMP_Text deckLabel;

        [SerializeField]
        private Button backButton;

        [SerializeField]
        private Button mapTemplate;

        [SerializeField]
        private Color openColor = new Color(0.85f, 0.87f, 0.9f);

        [SerializeField]
        private Color wonColor = new Color(0.93f, 0.76f, 0.30f);

        [SerializeField]
        private Color lockedColor = new Color(0.35f, 0.37f, 0.42f);

        [SerializeField]
        private Color lockedTextColor = new Color(0.75f, 0.78f, 0.82f);

        private readonly List<Button> _tiles = new List<Button>();

        private void OnEnable()
        {
            if (backButton != null)
            {
                backButton.onClick.AddListener(OnBack);
            }

            Build();
        }

        private void OnDisable()
        {
            if (backButton != null)
            {
                backButton.onClick.RemoveListener(OnBack);
            }

            foreach (var tile in _tiles)
            {
                if (tile != null)
                {
                    Destroy(tile.gameObject);
                }
            }

            _tiles.Clear();
        }

        private void Build()
        {
            var root = GameRoot.FindOrCreate();
            if (root.Data == null || root.Profile == null || mapTemplate == null)
            {
                return;
            }

            mapTemplate.gameObject.SetActive(false);
            if (deckLabel != null)
            {
                deckLabel.text = root.Strings.Format(DeckKey, root.Profile.ActiveDeck.Name);
            }

            foreach (var chapter in root.Data.Chapters)
            {
                if (chapterLabel != null)
                {
                    chapterLabel.text = root.Strings.Get(chapter.NameKey);
                }

                for (var i = 0; i < chapter.Maps.Count; i++)
                {
                    var map = chapter.Maps[i];
                    var unlocked = root.Profile.IsUnlocked(map.Id);
                    var stars = root.Profile.StarsOf(map.Id);
                    var waves = root.Data.WaveSets.TryGetValue(map.WaveSet, out var set) ? set.Waves.Count : 0;

                    var tile = Instantiate(mapTemplate, mapTemplate.transform.parent);
                    tile.name = map.Id;
                    tile.gameObject.SetActive(true);
                    tile.interactable = unlocked;
                    tile.image.color = !unlocked ? lockedColor : stars > 0 ? wonColor : openColor;
                    var label = tile.GetComponentInChildren<TMP_Text>();
                    if (!unlocked)
                    {
                        label.color = lockedTextColor;
                    }

                    var status = unlocked ? root.Strings.Format(StarsKey, stars, MaxStars) : root.Strings.Get(LockedKey);
                    label.text = $"{i + 1}. {root.Strings.Get(map.NameKey)}\n<size=75%>{root.Strings.Format(WavesKey, waves)}\n{status}</size>";

                    var mapId = map.Id;
                    tile.onClick.AddListener(() => Play(mapId));
                    _tiles.Add(tile);
                }
            }
        }

        private static void Play(string mapId)
        {
            GameRoot.FindOrCreate().SelectedMapId = mapId;
            SceneManager.LoadScene(SceneNames.Battle);
        }

        private static void OnBack()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
        }
    }
}
