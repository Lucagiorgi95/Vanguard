using UnityEditor;
using UnityEngine;

namespace Game.EditorTools.Setup
{
    /// <summary>
    /// Runs every setup step in order. Safe to repeat: each step only creates what is missing.
    /// Command line: -executeMethod Game.EditorTools.Setup.SetupAll.RunBatch
    /// </summary>
    public static class SetupAll
    {
        [MenuItem("Tools/Setup/Run All", priority = 100)]
        public static void Run()
        {
            ProjectSetup.SetupProject();
            PlaceholderArtSetup.Run();
            BattleVisualsSetup.Run();
            SceneSetup.Run();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] All setup steps completed.");
        }

        public static void RunBatch()
        {
            Run();
        }
    }
}
