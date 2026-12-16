using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Presentation.Bootstrap
{
    /// <summary>
    /// Entry point of the game (Boot scene): loads and validates the data, then opens the main menu.
    /// With invalid data it stays in Boot; the errors are in the console.
    /// </summary>
    public sealed class BootLoader : MonoBehaviour
    {
        [SerializeField]
        [Tooltip("Scene loaded once booting is complete.")]
        private string nextScene = SceneNames.MainMenu;

        private void Start()
        {
            Debug.Log($"[Boot] Vanguard {Application.version} started.");
            var root = GameRoot.FindOrCreate();
            if (!root.IsReady)
            {
                Debug.LogError("[Boot] Startup stopped: game data has errors (see [Data] messages above).");
                return;
            }

            var target = DevCommandLine.TryGetValue(DevCommandLine.StartSceneArg, out var requested) ? requested : nextScene;
            SceneManager.LoadScene(target);
        }
    }
}
