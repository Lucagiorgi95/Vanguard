using Game.Presentation;
using Game.Presentation.Art;
using Game.Presentation.Battle;
using Game.Presentation.CameraControl;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Game.EditorTools.Setup
{
    /// <summary>
    /// M1 scene content: main menu play button and the Battle scene (camera rig, light, bootstrap, HUD).
    /// Idempotent: each block is created only if its root object is missing, so manual tweaks survive.
    /// </summary>
    public static class SceneSetup
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";

        // Main menu.
        private const string PlayButtonName = "PlayButton";
        private const float PlayButtonFontSize = 40f;
        private static readonly Vector2 PlayButtonSize = new Vector2(480f, 96f);
        private static readonly Vector2 PlayButtonPosition = new Vector2(0f, -280f);
        private static readonly Color PlayButtonColor = new Color(0.93f, 0.76f, 0.30f);
        private static readonly Color PlayButtonTextColor = new Color(0.10f, 0.10f, 0.12f);

        // Battle camera and light.
        private const string CameraRigName = "CameraRig";
        private const float BattleFieldOfView = 40f;
        private const float BattleFarClip = 150f;
        private static readonly Color SkyColor = new Color(0.62f, 0.78f, 0.88f);
        private static readonly Vector3 SunEuler = new Vector3(50f, -35f, 0f);

        // Battle HUD.
        private const string HudName = "HUD";
        private const float HudMargin = 30f;
        private const float BaseHpFontSize = 40f;
        private const float DefeatTitleFontSize = 80f;
        private const float DefeatHintFontSize = 36f;
        private const float DefeatTitleOffsetY = 50f;
        private const float DefeatHintOffsetY = -50f;
        private static readonly Vector2 BaseHpSize = new Vector2(600f, 60f);
        private static readonly Vector2 DefeatTextSize = new Vector2(1400f, 120f);
        private static readonly Color DefeatOverlayColor = new Color(0f, 0f, 0f, 0.6f);

        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private const float MatchWidthOrHeight = 0.5f;

        [MenuItem("Tools/Setup/Scenes (M1)", priority = 2)]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            SetupMainMenu();
            SetupBattle();
            Debug.Log("[Setup] Scenes (M1) completed.");
        }

        private static void SetupMainMenu()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath(SceneNames.MainMenu), OpenSceneMode.Single);
            var canvas = Object.FindAnyObjectByType<Canvas>();
            if (canvas == null)
            {
                Debug.LogError("[Setup] MainMenu has no Canvas: run Tools/Setup/Project (M0) first.");
                return;
            }

            var subtitle = canvas.transform.Find("Subtitle");
            if (subtitle != null && subtitle.GetComponent<LocalizedText>() == null)
            {
                SetupUtility.SetString(subtitle.gameObject.AddComponent<LocalizedText>(), "key", "menu.subtitle");
            }

            if (canvas.transform.Find(PlayButtonName) == null)
            {
                var button = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
                button.name = PlayButtonName;
                button.transform.SetParent(canvas.transform, false);
                var rect = (RectTransform)button.transform;
                rect.sizeDelta = PlayButtonSize;
                rect.anchoredPosition = PlayButtonPosition;
                button.GetComponent<Image>().color = PlayButtonColor;

                var label = button.GetComponentInChildren<TextMeshProUGUI>();
                label.fontSize = PlayButtonFontSize;
                label.color = PlayButtonTextColor;
                SetupUtility.SetString(label.gameObject.AddComponent<LocalizedText>(), "key", "menu.play");

                // Explicit check: '??' bypasses Unity's overloaded null for destroyed/missing components.
                var view = canvas.GetComponent<MainMenuView>();
                if (view == null)
                {
                    view = canvas.gameObject.AddComponent<MainMenuView>();
                }

                SetupUtility.SetReference(view, "playButton", button.GetComponent<Button>());
            }

            EditorSceneManager.SaveScene(scene);
        }

        private static void SetupBattle()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath(SceneNames.Battle), OpenSceneMode.Single);

            var rig = GameObject.Find(CameraRigName);
            if (rig == null)
            {
                rig = CreateCameraRig();
            }

            var light = Object.FindAnyObjectByType<Light>();
            if (light != null && light.type == LightType.Directional)
            {
                light.transform.rotation = Quaternion.Euler(SunEuler);
            }

            if (Object.FindAnyObjectByType<BattleBootstrap>() == null)
            {
                var registry = AssetDatabase.LoadAssetAtPath<ModelRegistry>(PlaceholderArtSetup.RegistryPath);
                if (registry == null)
                {
                    Debug.LogError("[Setup] ModelRegistry missing: run Tools/Setup/Placeholder Art (M1) first.");
                }

                var bootstrap = new GameObject("Battle").AddComponent<BattleBootstrap>();
                SetupUtility.SetReference(bootstrap, "modelRegistry", registry);
                SetupUtility.SetReference(bootstrap, "cameraController", rig.GetComponent<BattleCameraController>());
            }

            if (GameObject.Find(HudName) == null)
            {
                CreateHud();
            }

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }

            EditorSceneManager.SaveScene(scene);
        }

        private static GameObject CreateCameraRig()
        {
            var rig = new GameObject(CameraRigName);
            var controller = rig.AddComponent<BattleCameraController>();

            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                camera.tag = "MainCamera";
            }

            camera.transform.SetParent(rig.transform, false);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SkyColor;
            camera.fieldOfView = BattleFieldOfView;
            camera.farClipPlane = BattleFarClip;
            SetupUtility.SetReference(controller, "targetCamera", camera);
            return rig;
        }

        private static void CreateHud()
        {
            var canvasObject = new GameObject(HudName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = MatchWidthOrHeight;

            var topLeft = new Vector2(0f, 1f);
            var baseHp = SetupUtility.CreateText(canvasObject.transform, "BaseHp", string.Empty, BaseHpFontSize,
                TextAlignmentOptions.Left, topLeft, topLeft, new Vector2(HudMargin, -HudMargin), BaseHpSize);

            var panel = new GameObject("DefeatPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvasObject.transform, false);
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.sizeDelta = Vector2.zero;
            panel.GetComponent<Image>().color = DefeatOverlayColor;

            var center = new Vector2(0.5f, 0.5f);
            var title = SetupUtility.CreateText(panel.transform, "DefeatTitle", string.Empty, DefeatTitleFontSize,
                TextAlignmentOptions.Center, center, center, new Vector2(0f, DefeatTitleOffsetY), DefeatTextSize);
            var hint = SetupUtility.CreateText(panel.transform, "DefeatHint", string.Empty, DefeatHintFontSize,
                TextAlignmentOptions.Center, center, center, new Vector2(0f, DefeatHintOffsetY), DefeatTextSize);
            panel.SetActive(false);

            var hud = canvasObject.AddComponent<BattleHud>();
            SetupUtility.SetReference(hud, "baseHpLabel", baseHp);
            SetupUtility.SetReference(hud, "defeatPanel", panel);
            SetupUtility.SetReference(hud, "defeatTitle", title);
            SetupUtility.SetReference(hud, "defeatHint", hint);
        }

        private static string ScenePath(string sceneName)
        {
            return $"{ScenesFolder}/{sceneName}.unity";
        }
    }
}
