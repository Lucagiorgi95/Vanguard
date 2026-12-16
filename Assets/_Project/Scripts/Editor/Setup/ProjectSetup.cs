using System.IO;
using Game.Presentation;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools.Setup
{
    /// <summary>
    /// M0 project setup: folders, scenes, build settings, player settings and TMP resources.
    /// Every step is idempotent, so running it again never overwrites existing work
    /// (existing scenes are left untouched).
    /// Menu: Tools/Setup/Project (M0). Command line: -executeMethod Game.EditorTools.Setup.ProjectSetup.RunBatch
    /// </summary>
    public static class ProjectSetup
    {
        private const string ProjectRoot = "Assets/_Project";
        private const string ScenesFolder = ProjectRoot + "/Scenes";
        private const string SettingsFolder = ProjectRoot + "/Settings";
        private const string DataFolder = "Assets/StreamingAssets/Data";
        private const string GitKeepFileName = ".gitkeep";

        private const string ProductName = "Vanguard";
        private const string CompanyName = "Vanguard Dev";
        private const int TargetScreenWidth = 1920;
        private const int TargetScreenHeight = 1080;

        private const string UguiPackagePath = "Packages/com.unity.ugui";
        private const string TmpEssentialsRelativePath = "Package Resources/TMP Essential Resources.unitypackage";
        private const string TmpSettingsAssetPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        // Main menu placeholder layout.
        private const float CanvasMatchWidthOrHeight = 0.5f;
        private const float TitleFontSize = 120f;
        private const float SubtitleFontSize = 36f;
        private const float TitleHeight = 200f;
        private const float SubtitleHeight = 60f;
        private const float SubtitleOffsetY = -140f;
        private static readonly Color MenuBackgroundColor = new Color(0.08f, 0.10f, 0.14f);

        /// <summary>Folders required by the architecture; the empty ones receive a .gitkeep.</summary>
        private static readonly string[] RequiredFolders =
        {
            ProjectRoot + "/Scripts/Core",
            ProjectRoot + "/Scripts/Presentation",
            ProjectRoot + "/Scripts/UI",
            ProjectRoot + "/Scripts/Editor",
            ProjectRoot + "/Prefabs",
            ScenesFolder,
            ProjectRoot + "/Materials",
            ProjectRoot + "/Art/Kenney",
            ProjectRoot + "/Tests/EditMode",
            SettingsFolder,
            DataFolder,
        };

        /// <summary>Leftovers of the Unity URP template that the game does not use.</summary>
        private static readonly string[] TemplateLeftovers =
        {
            "Assets/TutorialInfo",
            "Assets/Readme.asset",
            "Assets/Scenes/SampleScene.unity",
            "Assets/Settings/SampleSceneProfile.asset",
        };

        [MenuItem("Tools/Setup/Project (M0)", priority = 0)]
        public static void SetupProject()
        {
            RemoveTemplateLeftovers();
            CreateFolders();
            MoveTemplateSettings();
            ImportTmpEssentials();
            ConfigurePlayerSettings();
            CreateScenes();
            ConfigureBuildSettings();
            AddGitKeepToEmptyFolders();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Setup] Project setup (M0) completed.");
        }

        /// <summary>Entry point for -executeMethod in batch mode.</summary>
        public static void RunBatch()
        {
            SetupProject();
        }

        private static void RemoveTemplateLeftovers()
        {
            foreach (var path in TemplateLeftovers)
            {
                if (AssetExists(path))
                {
                    AssetDatabase.DeleteAsset(path);
                    Debug.Log($"[Setup] Removed template asset '{path}'.");
                }
            }

            // The template's Scenes folder is empty once SampleScene is gone.
            const string templateScenes = "Assets/Scenes";
            if (AssetDatabase.IsValidFolder(templateScenes)
                && AssetDatabase.FindAssets(string.Empty, new[] { templateScenes }).Length == 0)
            {
                AssetDatabase.DeleteAsset(templateScenes);
            }
        }

        private static void CreateFolders()
        {
            foreach (var folder in RequiredFolders)
            {
                EnsureFolder(folder);
            }
        }

        /// <summary>
        /// Moves URP assets and input actions under _Project. MoveAsset keeps GUIDs,
        /// so Graphics/Quality settings and the Input System keep their references.
        /// </summary>
        private static void MoveTemplateSettings()
        {
            MoveIfPresent("Assets/Settings", SettingsFolder + "/Rendering");
            EnsureFolder(SettingsFolder + "/Input");
            MoveIfPresent("Assets/InputSystem_Actions.inputactions", SettingsFolder + "/Input/InputSystem_Actions.inputactions");
        }

        private static void ImportTmpEssentials()
        {
            if (File.Exists(TmpSettingsAssetPath))
            {
                return;
            }

            var ugui = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(UguiPackagePath);
            if (ugui == null)
            {
                Debug.LogError("[Setup] Package com.unity.ugui not found: cannot import TextMeshPro resources.");
                return;
            }

            var packagePath = Path.Combine(ugui.resolvedPath, TmpEssentialsRelativePath);
            if (!File.Exists(packagePath))
            {
                Debug.LogError($"[Setup] TMP Essential Resources not found at '{packagePath}'.");
                return;
            }

            // In the interactive Editor this completes right away. In batch mode the import is
            // asynchronous, so the command-line setup passes -importPackage instead (see README).
            UnityEditor.AssetPackage.Package.Import(packagePath, false);
            Debug.Log("[Setup] Importing TMP Essential Resources.");
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.defaultScreenWidth = TargetScreenWidth;
            PlayerSettings.defaultScreenHeight = TargetScreenHeight;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            // Mono for fast iteration; the release build (M7) switches to IL2CPP.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        }

        private static void CreateScenes()
        {
            foreach (var sceneName in SceneNames.BuildOrder)
            {
                var path = ScenePath(sceneName);
                if (File.Exists(path))
                {
                    continue;
                }

                var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                PopulateScene(sceneName);
                EditorSceneManager.SaveScene(scene, path);
                Debug.Log($"[Setup] Created scene '{path}'.");
            }
        }

        private static void PopulateScene(string sceneName)
        {
            switch (sceneName)
            {
                case SceneNames.Boot:
                    new GameObject("Bootstrap", typeof(BootLoader));
                    break;
                case SceneNames.MainMenu:
                    SetCameraBackground(MenuBackgroundColor);
                    CreatePlaceholderMenu();
                    break;
                default:
                    // DeckBuilder, ChapterSelect and Battle get content in later milestones.
                    break;
            }
        }

        private static void CreatePlaceholderMenu()
        {
            var canvasObject = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(TargetScreenWidth, TargetScreenHeight);
            scaler.matchWidthOrHeight = CanvasMatchWidthOrHeight;

            CreateCenteredText(canvasObject.transform, "Title", ProductName, TitleFontSize, TitleHeight, 0f);
            CreateCenteredText(canvasObject.transform, "Subtitle", "M0", SubtitleFontSize, SubtitleHeight, SubtitleOffsetY);

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        private static void CreateCenteredText(Transform parent, string name, string text, float fontSize, float height, float offsetY)
        {
            var textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);

            var rect = (RectTransform)textObject.transform;
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(0f, height);
            rect.anchoredPosition = new Vector2(0f, offsetY);

            var label = textObject.GetComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
        }

        private static void SetCameraBackground(Color color)
        {
            var camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = color;
        }

        private static void ConfigureBuildSettings()
        {
            var scenes = new EditorBuildSettingsScene[SceneNames.BuildOrder.Length];
            for (var i = 0; i < scenes.Length; i++)
            {
                scenes[i] = new EditorBuildSettingsScene(ScenePath(SceneNames.BuildOrder[i]), true);
            }

            EditorBuildSettings.scenes = scenes;
        }

        private static void AddGitKeepToEmptyFolders()
        {
            foreach (var folder in RequiredFolders)
            {
                var isEmpty = Directory.GetFileSystemEntries(folder).Length == 0;
                if (isEmpty)
                {
                    File.WriteAllText(Path.Combine(folder, GitKeepFileName), string.Empty);
                }
            }
        }

        private static string ScenePath(string sceneName)
        {
            return $"{ScenesFolder}/{sceneName}.unity";
        }

        private static bool AssetExists(string path)
        {
            return AssetDatabase.IsValidFolder(path) || File.Exists(path);
        }

        private static void MoveIfPresent(string from, string to)
        {
            if (!AssetExists(from) || AssetExists(to))
            {
                return;
            }

            var error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogError($"[Setup] Cannot move '{from}' to '{to}': {error}");
            }
        }

        /// <summary>Creates a folder (and its parents) through the AssetDatabase so .meta files are generated.</summary>
        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
