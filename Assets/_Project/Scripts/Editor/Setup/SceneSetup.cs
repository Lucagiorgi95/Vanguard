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
    /// Scene content: main menu play button and the Battle scene (camera rig, light, bootstrap, HUD).
    /// Idempotent: objects are created only if missing; the generated HUD is rebuilt when its layout version changes.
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

        // Battle HUD (reference resolution 1920x1080).
        private const string HudName = "HUD";

        // Child added to generated HUDs; bump the name when the layout changes so old HUDs get rebuilt.
        private const string HudLayoutMarker = "_Layout_M2_2";
        private const float HudMargin = 30f;
        private const float InfoLineHeight = 52f;
        private const float BaseHpFontSize = 40f;
        private const float WaveFontSize = 34f;
        private const float CountdownFontSize = 28f;
        private const float PausedFontSize = 72f;
        private const float PausedOffsetY = 260f;
        private const float HintFontSize = 24f;
        private const float ButtonFontSize = 30f;
        private const float ButtonGap = 12f;
        private const float TextOutlineWidth = 0.2f;
        private const float EndTitleFontSize = 80f;
        private const float EndHintFontSize = 36f;
        private const float EndTitleOffsetY = 50f;
        private const float EndHintOffsetY = -50f;
        private const float PanelPadding = 18f;
        private const float TowerLineHeight = 44f;
        private const float TowerNameFontSize = 34f;
        private const float TowerTextFontSize = 24f;
        private const float TowerSmallFontSize = 20f;
        private static readonly Vector2 InfoSize = new Vector2(600f, 50f);
        private static readonly Vector2 BannerSize = new Vector2(1400f, 90f);
        private static readonly Vector2 HintSize = new Vector2(1100f, 50f);
        private static readonly Vector2 CallWaveSize = new Vector2(440f, 70f);
        private static readonly Vector2 SmallButtonSize = new Vector2(170f, 70f);
        private static readonly Vector2 SpeedButtonSize = new Vector2(110f, 70f);
        private static readonly Vector2 EndTextSize = new Vector2(1400f, 120f);
        private static readonly Vector2 TowerPanelSize = new Vector2(560f, 250f);
        private static readonly Vector2 TowerLineSize = new Vector2(524f, 44f);
        private static readonly Vector2 TowerDescriptionSize = new Vector2(524f, 70f);
        private static readonly Vector2 PriorityButtonSize = new Vector2(300f, 54f);
        private static readonly Color EndOverlayColor = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.12f, 0.85f);
        private static readonly Color AccentColor = new Color(0.93f, 0.76f, 0.30f);
        private static readonly Color NeutralColor = new Color(0.85f, 0.87f, 0.9f);
        private static readonly Color ButtonTextColor = new Color(0.10f, 0.10f, 0.12f);
        private static readonly Color SecondaryTextColor = new Color(0.75f, 0.78f, 0.82f);

        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private const float MatchWidthOrHeight = 0.5f;

        [MenuItem("Tools/Setup/Scenes", priority = 3)]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            SetupMainMenu();
            SetupBattle();
            Debug.Log("[Setup] Scenes completed.");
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

            var bootstrap = Object.FindAnyObjectByType<BattleBootstrap>();
            if (bootstrap == null)
            {
                bootstrap = new GameObject("Battle").AddComponent<BattleBootstrap>();
            }

            // References are reassigned on every run, so new fields get wired in existing scenes.
            var registry = AssetDatabase.LoadAssetAtPath<ModelRegistry>(PlaceholderArtSetup.RegistryPath);
            var visuals = AssetDatabase.LoadAssetAtPath<BattleVisuals>(BattleVisualsSetup.VisualsPath);
            if (registry == null || visuals == null)
            {
                Debug.LogError("[Setup] ModelRegistry or BattleVisuals missing: run Tools/Setup/Run All.");
            }

            SetupUtility.SetReference(bootstrap, "modelRegistry", registry);
            SetupUtility.SetReference(bootstrap, "visuals", visuals);
            SetupUtility.SetReference(bootstrap, "cameraController", rig.GetComponent<BattleCameraController>());

            // The HUD is generated: rebuild it when its layout is older than this script.
            var hud = GameObject.Find(HudName);
            if (hud != null && hud.transform.Find(HudLayoutMarker) == null)
            {
                Object.DestroyImmediate(hud);
                hud = null;
            }

            if (hud == null)
            {
                CreateHud(bootstrap);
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

        private static void CreateHud(BattleBootstrap bootstrap)
        {
            var canvasObject = new GameObject(HudName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = MatchWidthOrHeight;
            var root = canvasObject.transform;
            new GameObject(HudLayoutMarker).transform.SetParent(root, false);

            // Top left: base, wave, countdown.
            var topLeft = new Vector2(0f, 1f);
            var baseHp = SetupUtility.CreateText(root, "BaseHp", string.Empty, BaseHpFontSize,
                TextAlignmentOptions.Left, topLeft, topLeft, new Vector2(HudMargin, -HudMargin), InfoSize);
            var wave = SetupUtility.CreateText(root, "Wave", string.Empty, WaveFontSize,
                TextAlignmentOptions.Left, topLeft, topLeft, new Vector2(HudMargin, -HudMargin - InfoLineHeight), InfoSize);
            var countdown = SetupUtility.CreateText(root, "Countdown", string.Empty, CountdownFontSize,
                TextAlignmentOptions.Left, topLeft, topLeft, new Vector2(HudMargin, -HudMargin - InfoLineHeight * 2f), InfoSize);
            AddShadow(baseHp, wave, countdown);

            // Top centre: call wave; below it the pause banner.
            var topCenter = new Vector2(0.5f, 1f);
            var (callWave, callWaveLabel) = CreateButton(root, "CallWaveButton", topCenter, new Vector2(0f, -HudMargin), CallWaveSize, AccentColor);
            var paused = SetupUtility.CreateText(root, "PausedBanner", string.Empty, PausedFontSize,
                TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, PausedOffsetY), BannerSize);
            AddShadow(paused);

            // Top right: speed and pause.
            var topRight = new Vector2(1f, 1f);
            var (pause, pauseLabel) = CreateButton(root, "PauseButton", topRight, new Vector2(-HudMargin, -HudMargin), SmallButtonSize, NeutralColor);
            var (speed, speedLabel) = CreateButton(root, "SpeedButton", topRight,
                new Vector2(-HudMargin - SmallButtonSize.x - ButtonGap, -HudMargin), SpeedButtonSize, NeutralColor);

            // Bottom right: hint line (the bottom left belongs to the tower panel).
            var bottomRight = new Vector2(1f, 0f);
            var hint = SetupUtility.CreateText(root, "Hint", string.Empty, HintFontSize,
                TextAlignmentOptions.Right, bottomRight, bottomRight, new Vector2(-HudMargin, HudMargin), HintSize);
            AddShadow(hint);

            CreateTowerInfoPanel(root);

            // End of battle overlay (victory or defeat).
            var panel = new GameObject("EndPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root, false);
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.sizeDelta = Vector2.zero;
            panel.GetComponent<Image>().color = EndOverlayColor;

            var center = new Vector2(0.5f, 0.5f);
            var title = SetupUtility.CreateText(panel.transform, "EndTitle", string.Empty, EndTitleFontSize,
                TextAlignmentOptions.Center, center, center, new Vector2(0f, EndTitleOffsetY), EndTextSize);
            var endHint = SetupUtility.CreateText(panel.transform, "EndHint", string.Empty, EndHintFontSize,
                TextAlignmentOptions.Center, center, center, new Vector2(0f, EndHintOffsetY), EndTextSize);
            panel.SetActive(false);

            var hud = canvasObject.AddComponent<BattleHud>();
            SetupUtility.SetReference(hud, "battle", bootstrap);
            SetupUtility.SetReference(hud, "baseHpLabel", baseHp);
            SetupUtility.SetReference(hud, "waveLabel", wave);
            SetupUtility.SetReference(hud, "countdownLabel", countdown);
            SetupUtility.SetReference(hud, "callWaveButton", callWave);
            SetupUtility.SetReference(hud, "callWaveLabel", callWaveLabel);
            SetupUtility.SetReference(hud, "speedButton", speed);
            SetupUtility.SetReference(hud, "speedLabel", speedLabel);
            SetupUtility.SetReference(hud, "pauseButton", pause);
            SetupUtility.SetReference(hud, "pauseLabel", pauseLabel);
            SetupUtility.SetReference(hud, "pausedLabel", paused);
            SetupUtility.SetReference(hud, "hintLabel", hint);
            SetupUtility.SetReference(hud, "endPanel", panel);
            SetupUtility.SetReference(hud, "endTitle", title);
            SetupUtility.SetReference(hud, "endHint", endHint);
        }

        private static void CreateTowerInfoPanel(Transform root)
        {
            var bottomLeft = Vector2.zero;
            var panel = new GameObject("TowerInfo", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(root, false);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = bottomLeft;
            rect.anchorMax = bottomLeft;
            rect.pivot = bottomLeft;
            rect.anchoredPosition = new Vector2(HudMargin, HudMargin);
            rect.sizeDelta = TowerPanelSize;
            panel.GetComponent<Image>().color = PanelColor;

            var topLeft = new Vector2(0f, 1f);
            var name = SetupUtility.CreateText(panel.transform, "Name", string.Empty, TowerNameFontSize,
                TextAlignmentOptions.Left, topLeft, topLeft, new Vector2(PanelPadding, -PanelPadding), TowerLineSize);
            var level = SetupUtility.CreateText(panel.transform, "Level", string.Empty, TowerTextFontSize,
                TextAlignmentOptions.Right, topLeft, topLeft, new Vector2(PanelPadding, -PanelPadding), TowerLineSize);
            var stats = SetupUtility.CreateText(panel.transform, "Stats", string.Empty, TowerTextFontSize,
                TextAlignmentOptions.Left, topLeft, topLeft, new Vector2(PanelPadding, -PanelPadding - TowerLineHeight), TowerLineSize);
            var description = SetupUtility.CreateText(panel.transform, "Description", string.Empty, TowerSmallFontSize,
                TextAlignmentOptions.TopLeft, topLeft, topLeft, new Vector2(PanelPadding, -PanelPadding - TowerLineHeight * 2f), TowerDescriptionSize);
            description.color = SecondaryTextColor;
            var (priority, priorityLabel) = CreateButton(panel.transform, "PriorityButton", bottomLeft,
                new Vector2(PanelPadding, PanelPadding), PriorityButtonSize, NeutralColor);
            priorityLabel.fontSize = TowerTextFontSize;

            var info = root.gameObject.AddComponent<TowerInfoPanel>();
            SetupUtility.SetReference(info, "panel", panel);
            SetupUtility.SetReference(info, "nameLabel", name);
            SetupUtility.SetReference(info, "levelLabel", level);
            SetupUtility.SetReference(info, "statsLabel", stats);
            SetupUtility.SetReference(info, "descriptionLabel", description);
            SetupUtility.SetReference(info, "priorityButton", priority);
            SetupUtility.SetReference(info, "priorityLabel", priorityLabel);
        }

        private static (Button Button, TextMeshProUGUI Label) CreateButton(
            Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var go = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
            go.name = name;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = color;

            var label = go.GetComponentInChildren<TextMeshProUGUI>();
            label.text = string.Empty;
            label.fontSize = ButtonFontSize;
            label.color = ButtonTextColor;
            return (go.GetComponent<Button>(), label);
        }

        private static void AddShadow(params TextMeshProUGUI[] labels)
        {
            foreach (var label in labels)
            {
                label.fontStyle = FontStyles.Bold;
                label.outlineWidth = TextOutlineWidth;
                label.outlineColor = Color.black;
            }
        }

        private static string ScenePath(string sceneName)
        {
            return $"{ScenesFolder}/{sceneName}.unity";
        }
    }
}
