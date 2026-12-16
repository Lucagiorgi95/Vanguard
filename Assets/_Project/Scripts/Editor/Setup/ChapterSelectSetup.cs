using Game.Presentation;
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
    /// ChapterSelect scene: title with the chapter name, active deck, back button and a row of map tiles
    /// (one template cloned at runtime per map). Rebuilt when its layout marker is older than this script.
    /// </summary>
    public static class ChapterSelectSetup
    {
        private const string CanvasName = "ChapterSelectUI";
        private const string LayoutMarker = "_Layout_M6";

        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private const float MatchWidthOrHeight = 0.5f;
        private const float Margin = 30f;
        private const float Gap = 24f;
        private const float TitleFontSize = 52f;
        private const float SectionFontSize = 30f;
        private const float TileFontSize = 30f;
        private const float TopBarHeight = 70f;
        private const float DeckLabelY = -120f;
        private const float RowY = -60f;

        private static readonly Vector2 BackSize = new Vector2(220f, 64f);
        private static readonly Vector2 DeckLabelSize = new Vector2(1200f, 50f);
        private static readonly Vector2 TileSize = new Vector2(320f, 300f);
        private static readonly Color BackgroundColor = new Color(0.10f, 0.13f, 0.12f);
        private static readonly Color NeutralColor = new Color(0.85f, 0.87f, 0.9f);
        private static readonly Color SecondaryTextColor = new Color(0.75f, 0.78f, 0.82f);

        [MenuItem("Tools/Setup/Chapter Select Scene", priority = 5)]
        public static void RunFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Run();
            }
        }

        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(SceneSetup.ScenePath(SceneNames.ChapterSelect), OpenSceneMode.Single);
            var camera = Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = BackgroundColor;
            }

            var existing = GameObject.Find(CanvasName);
            if (existing != null && existing.transform.Find(LayoutMarker) == null)
            {
                Object.DestroyImmediate(existing);
                existing = null;
            }

            if (existing == null)
            {
                CreateCanvas();
            }

            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            }

            EditorSceneManager.SaveScene(scene);
        }

        private static void CreateCanvas()
        {
            var canvasObject = new GameObject(CanvasName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = MatchWidthOrHeight;
            var root = canvasObject.transform;
            new GameObject(LayoutMarker).transform.SetParent(root, false);
            var view = canvasObject.AddComponent<ChapterSelectView>();

            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var title = SetupUtility.CreateText(root, "ChapterTitle", string.Empty, TitleFontSize, TextAlignmentOptions.Left,
                topLeft, topLeft, new Vector2(Margin, -Margin), new Vector2(ReferenceWidth - BackSize.x - Margin * 3f, TopBarHeight));
            SceneSetup.AddShadow(title);
            var deck = SetupUtility.CreateText(root, "DeckLabel", string.Empty, SectionFontSize, TextAlignmentOptions.Left,
                topLeft, topLeft, new Vector2(Margin, DeckLabelY), DeckLabelSize);
            deck.color = SecondaryTextColor;
            var (back, backLabel) = SceneSetup.CreateButton(root, "BackButton", topRight, new Vector2(-Margin, -Margin), BackSize, NeutralColor);
            SetupUtility.SetString(backLabel.gameObject.AddComponent<LocalizedText>(), "key", "chapters.back");

            // Map tiles, centred in a row.
            var center = new Vector2(0.5f, 0.5f);
            var row = new GameObject("Maps", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            row.SetParent(root, false);
            row.anchorMin = new Vector2(0f, 0.5f);
            row.anchorMax = new Vector2(1f, 0.5f);
            row.pivot = center;
            row.offsetMin = new Vector2(Margin, RowY - TileSize.y * 0.5f);
            row.offsetMax = new Vector2(-Margin, RowY + TileSize.y * 0.5f);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = Gap;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var (tile, tileLabel) = SceneSetup.CreateButton(row, "MapTemplate", center, Vector2.zero, TileSize, NeutralColor);
            tileLabel.fontSize = TileFontSize;
            tileLabel.textWrappingMode = TextWrappingModes.Normal;

            SetupUtility.SetReference(view, "chapterLabel", title);
            SetupUtility.SetReference(view, "deckLabel", deck);
            SetupUtility.SetReference(view, "backButton", back);
            SetupUtility.SetReference(view, "mapTemplate", tile);
        }
    }
}
