using Game.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Main menu. Until chapter selection exists (M5) the play button opens the test battle.</summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        [SerializeField]
        private Button playButton;

        private void OnEnable()
        {
            if (playButton != null)
            {
                playButton.onClick.AddListener(OnPlay);
            }
        }

        private void OnDisable()
        {
            if (playButton != null)
            {
                playButton.onClick.RemoveListener(OnPlay);
            }
        }

        private static void OnPlay()
        {
            SceneManager.LoadScene(SceneNames.Battle);
        }
    }
}
