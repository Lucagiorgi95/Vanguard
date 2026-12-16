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
        private const string DecksButtonName = "DecksButton";
        private const string CoinsLabelName = "Coins";
        private const string DeckLabelName = "ActiveDeck";
        private const float MenuInfoFontSize = 30f;
        private static readonly Vector2 DecksButtonPosition = new Vector2(0f, -400f);
        private static readonly Vector2 MenuInfoSize = new Vector2(700f, 44f);
        private static readonly Color DecksButtonColor = new Color(0.85f, 0.87f, 0.9f);

        // Battle camera and light.
        private const string CameraRigName = "CameraRig";
        private const float BattleFieldOfView = 40f;
        private const float BattleFarClip = 150f;
        private static readonly Color SkyColor = new Color(0.62f, 0.78f, 0.88f);
        private static readonly Vector3 SunEuler = new Vector3(50f, -35f, 0f);

        // Battle HUD (reference resolution 1920x1080).
        private const string HudName = "HUD";

        // Child added to generated HUDs; bump the name when the layout changes so old HUDs get rebuilt.
        private const string HudLayoutMarker = "_Layout_M6";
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
        private const float EndTitleOffsetY = 230f;
        private const float EndStarsOffsetY = 140f;
        private const float EndRewardsOffsetY = 0f;
        private const float EndButtonsOffsetY = -170f;
        private const float EndHintOffsetY = -260f;
        private const float EndStarsFontSize = 44f;
        private const float EndRewardsFontSize = 30f;
        private static readonly Vector2 EndRewardsSize = new Vector2(1000f, 220f);
        private static readonly Vector2 EndButtonSize = new Vector2(260f, 76f);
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
        private static readonly Vector2 TowerPanelSize = new Vector2(560f, 300f);
        private static readonly Vector2 TowerLineSize = new Vector2(524f, 44f);
        private static readonly Vector2 TowerDescriptionSize = new Vector2(524f, 70f);
        private static readonly Vector2 PriorityButtonSize = new Vector2(300f, 54f);
        private static readonly Color EndOverlayColor = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.12f, 0.85f);
        private static readonly Color AccentColor = new Color(0.93f, 0.76f, 0.30f);
        private static readonly Color NeutralColor = new Color(0.85f, 0.87f, 0.9f);
        private static readonly Color ButtonTextColor = new Color(0.10f, 0.10f, 0.12f);
        private static readonly Color SecondaryTextColor = new Color(0.75f, 0.78f, 0.82f);

        // Ability bar (bottom centre).
        private const int AbilityButtonCount = 2;
        private const float AbilityNameFontSize = 26f;
        private const float AbilityKeyFontSize = 22f;
        private const float AbilityCooldownFontSize = 30f;
        private const float AbilityFrameHeight = 8f;
        private const float AbilityKeyPadding = 8f;
        private static readonly Vector2 AbilityButtonSize = new Vector2(220f, 90f);
        private static readonly Vector2 AbilityKeySize = new Vector2(60f, 30f);
        private static readonly Vector2 AbilityCooldownSize = new Vector2(70f, 36f);
        private static readonly Color AbilityButtonColor = new Color(0.95f, 0.55f, 0.45f);
        private static readonly Color AbilityShadeColor = new Color(0f, 0f, 0f, 0.6f);
        private static readonly Color AbilityCooldownTextColor = Color.white;

        // EXP bar and reserve.
        private const float ExpLabelOffsetY = 14f;
        private const float ReserveOffsetY = 60f;
        private static readonly Vector2 ExpBarSize = new Vector2(300f, 18f);
        private static readonly Vector2 BossBarSize = new Vector2(640f, 22f);
        private static readonly Vector2 BossNameSize = new Vector2(640f, 40f);
        private static readonly Color BossBackColor = new Color(0.1f, 0.05f, 0.05f, 0.85f);
        private static readonly Color BossFillColor = new Color(0.85f, 0.2f, 0.2f);
        private const float BossBarOffsetY = -170f;
        private static readonly Vector2 ReserveButtonSize = new Vector2(380f, 56f);
        private static readonly Color ExpBackColor = new Color(0.08f, 0.09f, 0.12f, 0.85f);
        private static readonly Color ExpFillColor = new Color(0.45f, 0.8f, 1f);

        // Card draft overlay.
        private const int DraftCardCount = 3;
        private const float DraftTitleFontSize = 56f;
        private const float DraftTitleOffsetY = 380f;
        private const float DraftQueuedGap = 60f;
        private const float DraftCardsOffsetY = 0f;
        private const float DraftRerollOffsetY = -340f;
        private const float CardGap = 48f;
        private const float CardPadding = 22f;
        private const float CardStripeHeight = 14f;
        private const float CardNameHeight = 64f;
        private const float CardLineHeight = 36f;
        private const float CardDescriptionHeight = 220f;
        private const float CardNameFontSize = 34f;
        private const float CardTextFontSize = 26f;
        private static readonly Vector2 CardSize = new Vector2(380f, 480f);
        private static readonly Vector2 RerollButtonSize = new Vector2(320f, 70f);
        private static readonly Color DraftOverlayColor = new Color(0.02f, 0.03f, 0.06f, 0.72f);
        private static readonly Color CardColor = new Color(0.13f, 0.15f, 0.2f, 0.97f);
        private static readonly Color CardHighlightColor = new Color(1f, 0.95f, 0.8f);
        private static readonly Color CardPressedColor = new Color(0.8f, 0.75f, 0.6f);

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
            DeckBuilderSetup.Run();
            ChapterSelectSetup.Run();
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
            }

            if (canvas.transform.Find(DecksButtonName) == null)
            {
                var center = new Vector2(0.5f, 0.5f);
                var (decks, decksLabel) = CreateButton(canvas.transform, DecksButtonName, center, Vector2.zero, PlayButtonSize, DecksButtonColor);
                Recenter(decks, DecksButtonPosition);
                decksLabel.fontSize = PlayButtonFontSize;
                SetupUtility.SetString(decksLabel.gameObject.AddComponent<LocalizedText>(), "key", "menu.decks");

                var topRight = new Vector2(1f, 1f);
                var coins = SetupUtility.CreateText(canvas.transform, CoinsLabelName, string.Empty, MenuInfoFontSize,
                    TextAlignmentOptions.Right, topRight, topRight, new Vector2(-HudMargin, -HudMargin), MenuInfoSize);
                coins.color = AccentColor;
                SetupUtility.CreateText(canvas.transform, DeckLabelName, string.Empty, MenuInfoFontSize,
                    TextAlignmentOptions.Right, topRight, topRight, new Vector2(-HudMargin, -HudMargin - MenuInfoSize.y), MenuInfoSize);
            }

            var menuView = canvas.GetComponent<MainMenuView>();
            if (menuView == null)
            {
                menuView = canvas.gameObject.AddComponent<MainMenuView>();
            }

            SetupUtility.SetReference(menuView, "playButton", canvas.transform.Find(PlayButtonName).GetComponent<Button>());
            SetupUtility.SetReference(menuView, "decksButton", canvas.transform.Find(DecksButtonName).GetComponent<Button>());
            SetupUtility.SetReference(menuView, "coinsLabel", canvas.transform.Find(CoinsLabelName).GetComponent<TextMeshProUGUI>());
            SetupUtility.SetReference(menuView, "deckLabel", canvas.transform.Find(DeckLabelName).GetComponent<TextMeshProUGUI>());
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

            // Below them: battle level and EXP bar.
            var level = SetupUtility.CreateText(root, "Level", string.Empty, WaveFontSize,
                TextAlignmentOptions.Left, topLeft, topLeft, new Vector2(HudMargin, -HudMargin - InfoLineHeight * 3f), InfoSize);
            AddShadow(level);
            var expBack = CreateImage(root, "ExpBar", topLeft, new Vector2(HudMargin, -HudMargin - InfoLineHeight * 4f), ExpBarSize, ExpBackColor);
            var expFill = CreateImage(expBack.transform, "Fill", Vector2.zero, Vector2.zero, Vector2.zero, ExpFillColor);
            expFill.anchorMin = Vector2.zero;
            expFill.anchorMax = new Vector2(0f, 1f);
            expFill.pivot = Vector2.zero;
            expFill.offsetMin = Vector2.zero;
            expFill.offsetMax = Vector2.zero;
            var exp = SetupUtility.CreateText(root, "Exp", string.Empty, HintFontSize, TextAlignmentOptions.Left, topLeft, topLeft,
                new Vector2(HudMargin + ExpBarSize.x + ButtonGap, -HudMargin - InfoLineHeight * 4f + ExpLabelOffsetY), InfoSize);
            AddShadow(exp);

            // Top centre: call wave; below it the pause banner.
            var topCenter = new Vector2(0.5f, 1f);
            var (callWave, callWaveLabel) = CreateButton(root, "CallWaveButton", topCenter, new Vector2(0f, -HudMargin), CallWaveSize, AccentColor);
            // Top centre, below the call wave button: boss name and health bar (hidden until a boss shows up).
            var bossBar = CreateImage(root, "BossBar", topCenter, new Vector2(0f, BossBarOffsetY), BossBarSize, BossBackColor);
            bossBar.pivot = topCenter;
            bossBar.anchoredPosition = new Vector2(0f, BossBarOffsetY);
            var bossFill = CreateImage(bossBar.transform, "Fill", Vector2.zero, Vector2.zero, Vector2.zero, BossFillColor);
            bossFill.anchorMin = Vector2.zero;
            bossFill.anchorMax = Vector2.one;
            bossFill.pivot = Vector2.zero;
            bossFill.offsetMin = Vector2.zero;
            bossFill.offsetMax = Vector2.zero;
            var bossName = SetupUtility.CreateText(bossBar.transform, "BossName", string.Empty, WaveFontSize,
                TextAlignmentOptions.Bottom, topCenter, new Vector2(0.5f, 0f), Vector2.zero, BossNameSize);
            AddShadow(bossName);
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

            // Bottom right, above the hint: the reserve slot.
            var (reserve, reserveLabel) = CreateButton(root, "ReserveButton", bottomRight,
                new Vector2(-HudMargin, HudMargin + ReserveOffsetY), ReserveButtonSize, NeutralColor);
            reserveLabel.fontSize = TowerTextFontSize;

            CreateAbilityBar(root, bootstrap);
            CreateCardDraft(root, bootstrap);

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
            endHint.color = SecondaryTextColor;
            var endStars = SetupUtility.CreateText(panel.transform, "EndStars", string.Empty, EndStarsFontSize,
                TextAlignmentOptions.Center, center, center, new Vector2(0f, EndStarsOffsetY), EndTextSize);
            endStars.color = AccentColor;
            var endRewards = SetupUtility.CreateText(panel.transform, "EndRewards", string.Empty, EndRewardsFontSize,
                TextAlignmentOptions.Top, center, center, new Vector2(0f, EndRewardsOffsetY), EndRewardsSize);
            AddShadow(title, endStars);
            var (menu, menuLabel) = CreateButton(panel.transform, "MenuButton", center, Vector2.zero, EndButtonSize, NeutralColor);
            Recenter(menu, new Vector2(-(EndButtonSize.x + ButtonGap), EndButtonsOffsetY));
            var (retry, retryLabel) = CreateButton(panel.transform, "RetryButton", center, Vector2.zero, EndButtonSize, AccentColor);
            Recenter(retry, new Vector2(0f, EndButtonsOffsetY));
            var (nextMap, nextMapLabel) = CreateButton(panel.transform, "NextMapButton", center, Vector2.zero, EndButtonSize, AccentColor);
            Recenter(nextMap, new Vector2(EndButtonSize.x + ButtonGap, EndButtonsOffsetY));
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
            SetupUtility.SetReference(hud, "endStars", endStars);
            SetupUtility.SetReference(hud, "endRewards", endRewards);
            SetupUtility.SetReference(hud, "menuButton", menu);
            SetupUtility.SetReference(hud, "menuLabel", menuLabel);
            SetupUtility.SetReference(hud, "retryButton", retry);
            SetupUtility.SetReference(hud, "retryLabel", retryLabel);
            SetupUtility.SetReference(hud, "nextMapButton", nextMap);
            SetupUtility.SetReference(hud, "nextMapLabel", nextMapLabel);
            SetupUtility.SetReference(hud, "bossBar", bossBar.gameObject);
            SetupUtility.SetReference(hud, "bossName", bossName);
            SetupUtility.SetReference(hud, "bossFill", bossFill);
            SetupUtility.SetReference(hud, "levelLabel", level);
            SetupUtility.SetReference(hud, "expLabel", exp);
            SetupUtility.SetReference(hud, "expFill", expFill);
            SetupUtility.SetReference(hud, "reserveButton", reserve);
            SetupUtility.SetReference(hud, "reserveLabel", reserveLabel);
        }

        /// <summary>Ability buttons at the bottom centre: name, key, cooldown shade and seconds, aiming strip.</summary>
        private static void CreateAbilityBar(Transform root, BattleBootstrap bootstrap)
        {
            var bar = root.gameObject.AddComponent<AbilityBar>();
            SetupUtility.SetReference(bar, "battle", bootstrap);
            var serialized = new SerializedObject(bar);
            var buttons = serialized.FindProperty("buttons");
            buttons.arraySize = AbilityButtonCount;
            var bottom = new Vector2(0.5f, 0f);
            for (var i = 0; i < AbilityButtonCount; i++)
            {
                var x = (i - (AbilityButtonCount - 1) * 0.5f) * (AbilityButtonSize.x + ButtonGap);
                var (button, nameLabel) = CreateButton(root, $"Ability{i + 1}", bottom, Vector2.zero, AbilityButtonSize, AbilityButtonColor);
                var rect = (RectTransform)button.transform;
                rect.pivot = bottom;
                rect.anchoredPosition = new Vector2(x, HudMargin + HintSize.y + ButtonGap); // Above the hint line.
                nameLabel.fontSize = AbilityNameFontSize;

                var shade = CreateImage(rect, "CooldownShade", Vector2.zero, Vector2.zero, Vector2.zero, AbilityShadeColor);
                shade.anchorMin = Vector2.zero;
                shade.anchorMax = new Vector2(1f, 0f);
                shade.offsetMin = Vector2.zero;
                shade.offsetMax = Vector2.zero;
                shade.GetComponent<Image>().raycastTarget = false;
                var topRight = new Vector2(1f, 1f);
                var cooldown = SetupUtility.CreateText(rect, "Cooldown", string.Empty, AbilityCooldownFontSize,
                    TextAlignmentOptions.TopRight, topRight, topRight, new Vector2(-AbilityKeyPadding, -AbilityKeyPadding), AbilityCooldownSize);
                cooldown.color = AbilityCooldownTextColor;
                AddShadow(cooldown);
                var topLeft = new Vector2(0f, 1f);
                var key = SetupUtility.CreateText(rect, "Key", string.Empty, AbilityKeyFontSize,
                    TextAlignmentOptions.TopLeft, topLeft, topLeft, new Vector2(AbilityKeyPadding, -AbilityKeyPadding), AbilityKeySize);
                key.color = ButtonTextColor;
                var top = new Vector2(0.5f, 1f);
                var frame = CreateImage(rect, "Aiming", top, Vector2.zero, new Vector2(AbilityButtonSize.x, AbilityFrameHeight), AccentColor);
                frame.gameObject.SetActive(false);

                var element = buttons.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("button").objectReferenceValue = button;
                element.FindPropertyRelative("nameLabel").objectReferenceValue = nameLabel;
                element.FindPropertyRelative("keyLabel").objectReferenceValue = key;
                element.FindPropertyRelative("cooldownShade").objectReferenceValue = shade;
                element.FindPropertyRelative("cooldownLabel").objectReferenceValue = cooldown;
                element.FindPropertyRelative("aimingFrame").objectReferenceValue = frame.gameObject;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Moves a button to the centre-pivot position <paramref name="position"/>.</summary>
        internal static void Recenter(Button button, Vector2 position)
        {
            var rect = (RectTransform)button.transform;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
        }

        /// <summary>Level-up overlay: dimmed backdrop, title, three cards, reroll button.</summary>
        private static void CreateCardDraft(Transform root, BattleBootstrap bootstrap)
        {
            var overlay = CreateImage(root, "CardDraft", Vector2.zero, Vector2.zero, Vector2.zero, DraftOverlayColor);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = Vector2.zero;
            overlay.offsetMax = Vector2.zero;

            var center = new Vector2(0.5f, 0.5f);
            var title = SetupUtility.CreateText(overlay, "Title", string.Empty, DraftTitleFontSize,
                TextAlignmentOptions.Center, center, center, new Vector2(0f, DraftTitleOffsetY), BannerSize);
            var queued = SetupUtility.CreateText(overlay, "Queued", string.Empty, TowerTextFontSize,
                TextAlignmentOptions.Center, center, center, new Vector2(0f, DraftTitleOffsetY - DraftQueuedGap), BannerSize);
            queued.color = SecondaryTextColor;
            AddShadow(title);

            var cards = new Object[DraftCardCount];
            for (var i = 0; i < DraftCardCount; i++)
            {
                var x = (i - (DraftCardCount - 1) * 0.5f) * (CardSize.x + CardGap);
                cards[i] = CreateCard(overlay, $"Card{i + 1}", new Vector2(x, DraftCardsOffsetY));
            }

            var (reroll, rerollLabel) = CreateButton(overlay, "RerollButton", center, new Vector2(0f, DraftRerollOffsetY), RerollButtonSize, NeutralColor);
            ((RectTransform)reroll.transform).pivot = center;
            ((RectTransform)reroll.transform).anchoredPosition = new Vector2(0f, DraftRerollOffsetY);

            var view = root.gameObject.AddComponent<CardDraftView>();
            SetupUtility.SetReference(view, "battle", bootstrap);
            SetupUtility.SetReference(view, "root", overlay.gameObject);
            SetupUtility.SetReference(view, "titleLabel", title);
            SetupUtility.SetReference(view, "queuedLabel", queued);
            SetupUtility.SetReference(view, "rerollButton", reroll);
            SetupUtility.SetReference(view, "rerollLabel", rerollLabel);
            SetupUtility.SetReferenceArray(view, "cards", cards);
            overlay.gameObject.SetActive(false);
        }

        internal static CardView CreateCard(Transform parent, string name, Vector2 position)
        {
            var center = new Vector2(0.5f, 0.5f);
            var card = CreateImage(parent, name, center, position, CardSize, CardColor);
            card.pivot = center;
            card.anchoredPosition = position;
            var button = card.gameObject.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = CardHighlightColor;
            colors.pressedColor = CardPressedColor;
            button.colors = colors;

            var top = new Vector2(0.5f, 1f);
            var stripe = CreateImage(card, "RarityStripe", top, Vector2.zero, new Vector2(CardSize.x, CardStripeHeight), Color.white);
            stripe.pivot = top;
            stripe.anchoredPosition = Vector2.zero;

            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var textWidth = CardSize.x - CardPadding * 2f;
            var nameLabel = SetupUtility.CreateText(card, "Name", string.Empty, CardNameFontSize, TextAlignmentOptions.Center,
                top, top, new Vector2(0f, -CardStripeHeight - CardPadding), new Vector2(textWidth, CardNameHeight));
            nameLabel.fontStyle = FontStyles.Bold;
            var typeLabel = SetupUtility.CreateText(card, "Type", string.Empty, TowerTextFontSize, TextAlignmentOptions.Left,
                topLeft, topLeft, new Vector2(CardPadding, -CardStripeHeight - CardPadding - CardNameHeight), new Vector2(textWidth * 0.5f, CardLineHeight));
            var rarityLabel = SetupUtility.CreateText(card, "Rarity", string.Empty, TowerTextFontSize, TextAlignmentOptions.Right,
                topRight, topRight, new Vector2(-CardPadding, -CardStripeHeight - CardPadding - CardNameHeight), new Vector2(textWidth * 0.5f, CardLineHeight));
            var description = SetupUtility.CreateText(card, "Description", string.Empty, CardTextFontSize, TextAlignmentOptions.TopLeft,
                topLeft, topLeft, new Vector2(CardPadding, -CardStripeHeight - CardPadding * 2f - CardNameHeight - CardLineHeight),
                new Vector2(textWidth, CardDescriptionHeight));
            var bottom = new Vector2(0.5f, 0f);
            var footer = SetupUtility.CreateText(card, "Footer", string.Empty, TowerSmallFontSize, TextAlignmentOptions.Center,
                bottom, bottom, new Vector2(0f, CardPadding), new Vector2(textWidth, CardLineHeight));
            footer.color = AccentColor;

            var view = card.gameObject.AddComponent<CardView>();
            SetupUtility.SetReference(view, "button", button);
            SetupUtility.SetReference(view, "frame", card.GetComponent<Image>());
            SetupUtility.SetReference(view, "rarityStripe", stripe.GetComponent<Image>());
            SetupUtility.SetReference(view, "nameLabel", nameLabel);
            SetupUtility.SetReference(view, "typeLabel", typeLabel);
            SetupUtility.SetReference(view, "rarityLabel", rarityLabel);
            SetupUtility.SetReference(view, "descriptionLabel", description);
            SetupUtility.SetReference(view, "footerLabel", footer);
            return view;
        }

        /// <summary>A plain uGUI Image anchored (and pivoted) at <paramref name="anchor"/>.</summary>
        internal static RectTransform CreateImage(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return rect;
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
            var mergeHint = SetupUtility.CreateText(panel.transform, "MergeHint", string.Empty, TowerSmallFontSize,
                TextAlignmentOptions.TopLeft, topLeft, topLeft, new Vector2(PanelPadding, -PanelPadding - TowerLineHeight * 2f - TowerDescriptionSize.y), TowerLineSize);
            mergeHint.color = AccentColor;
            var (priority, priorityLabel) = CreateButton(panel.transform, "PriorityButton", bottomLeft,
                new Vector2(PanelPadding, PanelPadding), PriorityButtonSize, NeutralColor);
            priorityLabel.fontSize = TowerTextFontSize;

            var info = root.gameObject.AddComponent<TowerInfoPanel>();
            SetupUtility.SetReference(info, "panel", panel);
            SetupUtility.SetReference(info, "nameLabel", name);
            SetupUtility.SetReference(info, "levelLabel", level);
            SetupUtility.SetReference(info, "statsLabel", stats);
            SetupUtility.SetReference(info, "descriptionLabel", description);
            SetupUtility.SetReference(info, "mergeHintLabel", mergeHint);
            SetupUtility.SetReference(info, "priorityButton", priority);
            SetupUtility.SetReference(info, "priorityLabel", priorityLabel);
        }

        internal static (Button Button, TextMeshProUGUI Label) CreateButton(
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

        internal static void AddShadow(params TextMeshProUGUI[] labels)
        {
            foreach (var label in labels)
            {
                label.fontStyle = FontStyles.Bold;
                label.outlineWidth = TextOutlineWidth;
                label.outlineColor = Color.black;
            }
        }

        internal static string ScenePath(string sceneName)
        {
            return $"{ScenesFolder}/{sceneName}.unity";
        }
    }
}
