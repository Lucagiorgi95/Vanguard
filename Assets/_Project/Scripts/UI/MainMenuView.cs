using Game.Presentation;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Main menu: play (opens the chapter screen),
    /// decks and collection, and the player's coins.
    /// </summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        private const string CoinsKey = "menu.coins";
        private const string DeckKey = "menu.activeDeck";

        [SerializeField]
        private Button playButton;

        [SerializeField]
        private Button decksButton;

        [SerializeField]
        private TMP_Text coinsLabel;

        [SerializeField]
        private TMP_Text deckLabel;

        private void OnEnable()
        {
            if (playButton != null)
            {
                playButton.onClick.AddListener(OnPlay);
            }

            if (decksButton != null)
            {
                decksButton.onClick.AddListener(OnDecks);
            }

            var root = GameRoot.FindOrCreate();
            if (root.Profile == null)
            {
                return;
            }

            if (coinsLabel != null)
            {
                coinsLabel.text = root.Strings.Format(CoinsKey, root.Profile.Coins);
            }

            if (deckLabel != null)
            {
                deckLabel.text = root.Strings.Format(DeckKey, root.Profile.ActiveDeck.Name);
            }
        }

        private void OnDisable()
        {
            if (playButton != null)
            {
                playButton.onClick.RemoveListener(OnPlay);
            }

            if (decksButton != null)
            {
                decksButton.onClick.RemoveListener(OnDecks);
            }
        }

        private static void OnPlay()
        {
            SceneManager.LoadScene(SceneNames.ChapterSelect);
        }

        private static void OnDecks()
        {
            SceneManager.LoadScene(SceneNames.DeckBuilder);
        }
    }
}
