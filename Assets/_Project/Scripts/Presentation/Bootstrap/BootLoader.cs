using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Presentation.Bootstrap
{
    /// <summary>
    /// Entry point of the game (Boot scene). For now it only moves on to the main menu;
    /// from M1 it will also load and validate the JSON data before doing so.
    /// </summary>
    public sealed class BootLoader : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Scene loaded once booting is complete.")]
        private string nextScene = SceneNames.MainMenu;

        private void Start()
        {
            Debug.Log($"[Boot] Vanguard {Application.version} started, loading '{nextScene}'.");
            SceneManager.LoadScene(nextScene);
        }
    }
}
