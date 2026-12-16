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
    /// DeckBuilder scene: top bar (title, coins, back), deck tabs with new/delete, the collection grid
    /// (one tile template cloned at runtime per card), the deck summary and the selected card panel.
    /// The canvas is generated: it is rebuilt when its layout marker is older than this script.
    /// </summary>
    public static class DeckBuilderSetup
    {
        private const string CanvasName = "DeckBuilderUI";
        private const string LayoutMarker = "_Layout_M5";

        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private const float MatchWidthOrHeight = 0.5f;
        private const float Margin = 30f;
        private const float Gap = 12f;
        private const float TitleFontSize = 48f;
        private const float SectionFontSize = 30f;
        private const float TextFontSize = 26f;
        private const float SmallFontSize = 22f;
        private const float TopBarHeight = 64f;
        private const float TabsY = -110f;
        private const float SectionTitleY = -195f;
        private const float SectionTitleHeight = 44f;
        private const float BodyTopY = -245f;
        private const float CollectionWidth = 1200f;
        private const int GridColumns = 5;
        private const float CardScale = 0.8f;
        private const float DetailGap = 16f;
        private const float StripeWidth = 10f;
        private const float RarityStripeHeight = 6f;
        private const float TilePadding = 12f;
        private const float ScrollSensitivity = 40f;

        private static readonly Vector2 TabSize = new Vector2(240f, 64f);
        private static readonly Vector2 NewDeckSize = new Vector2(260f, 64f);
        private static readonly Vector2 DeleteDeckSize = new Vector2(360f, 64f);
        private static readonly Vector2 BackSize = new Vector2(200f, 64f);
        private static readonly Vector2 CoinsSize = new Vector2(500f, 64f);
        private static readonly Vector2 TileSize = new Vector2(228f, 140f);
        private static readonly Vector2 TileNameSize = new Vector2(196f, 66f);
        private static readonly Vector2 TileInfoSize = new Vector2(100f, 30f);
        private static readonly Vector2 InDeckSize = new Vector2(110f, 30f);
        private static readonly Vector2 CountsSize = new Vector2(630f, 170f);
        private static readonly Vector2 StatusSize = new Vector2(630f, 40f);
        private static readonly Vector2 SideTextSize = new Vector2(310f, 44f);
        private static readonly Vector2 UpgradeSize = new Vector2(310f, 100f);
        private static readonly Vector2 ToggleSize = new Vector2(310f, 76f);
        private static readonly Color BackgroundColor = new Color(0.09f, 0.11f, 0.15f);
        private static readonly Color PanelColor = new Color(0.06f, 0.07f, 0.1f, 0.9f);
        private static readonly Color TileColor = new Color(0.13f, 0.15f, 0.2f, 1f);
        private static readonly Color TileSelectedColor = new Color(0.3f, 0.34f, 0.44f, 1f);
        private static readonly Color AccentColor = new Color(0.93f, 0.76f, 0.30f);
        private static readonly Color NeutralColor = new Color(0.85f, 0.87f, 0.9f);
        private static readonly Color SecondaryTextColor = new Color(0.75f, 0.78f, 0.82f);
        private static readonly Color DarkTextColor = new Color(0.10f, 0.10f, 0.12f);
        private static readonly Color UpgradeColor = new Color(0.45f, 0.90f, 0.55f);

        [MenuItem("Tools/Setup/Deck Builder Scene", priority = 4)]
        public static void RunFromMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Run();
            }
        }

        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(SceneSetup.ScenePath(SceneNames.DeckBuilder), OpenSceneMode.Single);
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
            var view = canvasObject.AddComponent<DeckBuilderView>();

            // Top bar.
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);
            var title = SetupUtility.CreateText(root, "Title", string.Empty, TitleFontSize, TextAlignmentOptions.Left,
                topLeft, topLeft, new Vector2(Margin, -Margin), new Vector2(CollectionWidth, TopBarHeight));
            Localize(title, "deckbuilder.title");
            SceneSetup.AddShadow(title);
            var (back, backLabel) = SceneSetup.CreateButton(root, "BackButton", topRight, new Vector2(-Margin, -Margin), BackSize, NeutralColor);
            Localize(backLabel, "deckbuilder.back");
            var coins = SetupUtility.CreateText(root, "Coins", string.Empty, SectionFontSize, TextAlignmentOptions.Right,
                topRight, topRight, new Vector2(-Margin - BackSize.x - Gap * 2f, -Margin), CoinsSize);
            coins.color = AccentColor;
            SceneSetup.AddShadow(coins);

            // Deck tabs: [template] ... [+ new] [delete], laid out left to right.
            var tabs = new GameObject("DeckTabs", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
            tabs.SetParent(root, false);
            tabs.anchorMin = topLeft;
            tabs.anchorMax = topRight;
            tabs.pivot = topLeft;
            tabs.offsetMin = new Vector2(Margin, TabsY - TabSize.y);
            tabs.offsetMax = new Vector2(-Margin, TabsY);
            var layout = tabs.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = Gap;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var (tabTemplate, _) = SceneSetup.CreateButton(tabs, "DeckTab", topLeft, Vector2.zero, TabSize, NeutralColor);
            var (newDeck, newDeckLabel) = SceneSetup.CreateButton(tabs, "NewDeckButton", topLeft, Vector2.zero, NewDeckSize, UpgradeColor);
            Localize(newDeckLabel, "deckbuilder.newDeck");
            var (deleteDeck, deleteDeckLabel) = SceneSetup.CreateButton(tabs, "DeleteDeckButton", topLeft, Vector2.zero, DeleteDeckSize, NeutralColor);
            newDeckLabel.fontSize = TextFontSize;
            deleteDeckLabel.fontSize = TextFontSize;

            var tiles = CreateCollection(root);
            CreateDeckSide(root, view);

            SetupUtility.SetReference(view, "coinsLabel", coins);
            SetupUtility.SetReference(view, "backButton", back);
            SetupUtility.SetReference(view, "deckTabTemplate", tabTemplate);
            SetupUtility.SetReference(view, "newDeckButton", newDeck);
            SetupUtility.SetReference(view, "deleteDeckButton", deleteDeck);
            SetupUtility.SetReference(view, "deleteDeckLabel", deleteDeckLabel);
            SetupUtility.SetReference(view, "tileTemplate", tiles);
        }

        /// <summary>Left: section title and a vertical scroll view with a fixed-column grid of tiles.</summary>
        private static CardTileView CreateCollection(Transform root)
        {
            var topLeft = new Vector2(0f, 1f);
            var sectionTitle = SetupUtility.CreateText(root, "CollectionTitle", string.Empty, SectionFontSize, TextAlignmentOptions.Left,
                topLeft, topLeft, new Vector2(Margin, SectionTitleY), new Vector2(CollectionWidth, SectionTitleHeight));
            Localize(sectionTitle, "deckbuilder.collectionTitle");

            var scroll = new GameObject("Collection", typeof(RectTransform), typeof(Image), typeof(ScrollRect)).GetComponent<RectTransform>();
            scroll.SetParent(root, false);
            scroll.anchorMin = Vector2.zero;
            scroll.anchorMax = topLeft;
            scroll.pivot = topLeft;
            scroll.offsetMin = new Vector2(Margin, Margin);
            scroll.offsetMax = new Vector2(Margin + CollectionWidth, BodyTopY);
            scroll.GetComponent<Image>().color = PanelColor;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(scroll, false);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(Gap, Gap);
            viewport.offsetMax = new Vector2(-Gap, -Gap);

            var content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = topLeft;
            content.anchorMax = Vector2.one;
            content.pivot = topLeft;
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            var grid = content.GetComponent<GridLayoutGroup>();
            grid.cellSize = TileSize;
            grid.spacing = new Vector2(Gap, Gap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scrollRect = scroll.GetComponent<ScrollRect>();
            scrollRect.viewport = viewport;
            scrollRect.content = content;
            scrollRect.horizontal = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = ScrollSensitivity;

            return CreateTile(content);
        }

        private static CardTileView CreateTile(Transform parent)
        {
            var topLeft = new Vector2(0f, 1f);
            var tile = SceneSetup.CreateImage(parent, "TileTemplate", topLeft, Vector2.zero, TileSize, TileColor);
            var button = tile.gameObject.AddComponent<Button>();

            // First child: drawn behind the rest, so it reads as a lighter background when selected.
            var selected = Stretch(SceneSetup.CreateImage(tile, "Selected", Vector2.zero, Vector2.zero, Vector2.zero, TileSelectedColor));
            var typeStripe = SceneSetup.CreateImage(tile, "TypeStripe", Vector2.zero, Vector2.zero, Vector2.zero, Color.white);
            typeStripe.anchorMin = Vector2.zero;
            typeStripe.anchorMax = new Vector2(0f, 1f);
            typeStripe.offsetMin = Vector2.zero;
            typeStripe.offsetMax = new Vector2(StripeWidth, 0f);
            var rarityStripe = SceneSetup.CreateImage(tile, "RarityStripe", Vector2.zero, Vector2.zero, Vector2.zero, Color.white);
            rarityStripe.anchorMin = topLeft;
            rarityStripe.anchorMax = Vector2.one;
            rarityStripe.offsetMin = new Vector2(StripeWidth, -RarityStripeHeight);
            rarityStripe.offsetMax = Vector2.zero;

            var name = SetupUtility.CreateText(tile, "Name", string.Empty, SmallFontSize, TextAlignmentOptions.TopLeft,
                topLeft, topLeft, new Vector2(StripeWidth + TilePadding, -RarityStripeHeight - TilePadding), TileNameSize);
            name.fontStyle = FontStyles.Bold;
            var bottomLeft = Vector2.zero;
            var info = SetupUtility.CreateText(tile, "Info", string.Empty, SmallFontSize, TextAlignmentOptions.BottomLeft,
                bottomLeft, bottomLeft, new Vector2(StripeWidth + TilePadding, TilePadding), TileInfoSize);
            info.color = SecondaryTextColor;
            var bottomRight = new Vector2(1f, 0f);
            var inDeck = SceneSetup.CreateImage(tile, "InDeck", bottomRight, new Vector2(-TilePadding, TilePadding), InDeckSize, AccentColor);
            var inDeckLabel = SetupUtility.CreateText(inDeck, "Label", string.Empty, SmallFontSize * 0.8f, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, InDeckSize);
            inDeckLabel.color = DarkTextColor;
            Localize(inDeckLabel, "deckbuilder.inDeck");
            foreach (var label in tile.GetComponentsInChildren<TextMeshProUGUI>())
            {
                label.raycastTarget = false;
            }

            var view = tile.gameObject.AddComponent<CardTileView>();
            SetupUtility.SetReference(view, "button", button);
            SetupUtility.SetReference(view, "typeStripe", typeStripe.GetComponent<Image>());
            SetupUtility.SetReference(view, "rarityStripe", rarityStripe.GetComponent<Image>());
            SetupUtility.SetReference(view, "nameLabel", name);
            SetupUtility.SetReference(view, "infoLabel", info);
            SetupUtility.SetReference(view, "inDeckMark", inDeck.gameObject);
            SetupUtility.SetReference(view, "selectedFrame", selected.gameObject);
            return view;
        }

        /// <summary>Right: deck summary (slots per type, playable or not), then the selected card and its actions.</summary>
        private static void CreateDeckSide(Transform root, DeckBuilderView view)
        {
            var topRight = new Vector2(1f, 1f);
            var sideWidth = ReferenceWidth - Margin * 3f - CollectionWidth;
            var sideX = -Margin - sideWidth;
            var deckTitle = SetupUtility.CreateText(root, "DeckTitle", string.Empty, SectionFontSize, TextAlignmentOptions.Left,
                topRight, new Vector2(0f, 1f), new Vector2(sideX, SectionTitleY), new Vector2(sideWidth, SectionTitleHeight));
            Localize(deckTitle, "deckbuilder.deckTitle");
            var counts = SetupUtility.CreateText(root, "Counts", string.Empty, TextFontSize, TextAlignmentOptions.TopLeft,
                topRight, new Vector2(0f, 1f), new Vector2(sideX, BodyTopY), CountsSize);
            var statusY = BodyTopY - CountsSize.y;
            var status = SetupUtility.CreateText(root, "Status", string.Empty, TextFontSize, TextAlignmentOptions.TopLeft,
                topRight, new Vector2(0f, 1f), new Vector2(sideX, statusY), StatusSize);
            status.fontStyle = FontStyles.Bold;

            // The card, scaled down, with its texts and buttons on its right.
            var cardTop = statusY - StatusSize.y - DetailGap;
            var card = SceneSetup.CreateCard(root, "SelectedCard", Vector2.zero);
            var cardRect = (RectTransform)card.transform;
            cardRect.anchorMin = topRight;
            cardRect.anchorMax = topRight;
            cardRect.pivot = new Vector2(0f, 1f);
            cardRect.anchoredPosition = new Vector2(sideX, cardTop);
            cardRect.localScale = Vector3.one * CardScale;
            card.Button.interactable = false;

            var cardWidth = cardRect.sizeDelta.x * CardScale;
            var columnX = sideX + cardWidth + DetailGap;
            var pivot = new Vector2(0f, 1f);
            var level = SetupUtility.CreateText(root, "Level", string.Empty, TextFontSize, TextAlignmentOptions.TopLeft,
                topRight, pivot, new Vector2(columnX, cardTop), SideTextSize);
            level.fontStyle = FontStyles.Bold;
            var fragments = SetupUtility.CreateText(root, "Fragments", string.Empty, TextFontSize, TextAlignmentOptions.TopLeft,
                topRight, pivot, new Vector2(columnX, cardTop - SideTextSize.y), SideTextSize);
            fragments.color = SecondaryTextColor;
            var (upgrade, upgradeLabel) = SceneSetup.CreateButton(root, "UpgradeButton", topRight, Vector2.zero, UpgradeSize, UpgradeColor);
            Place(upgrade, pivot, new Vector2(columnX, cardTop - SideTextSize.y * 2f - DetailGap));
            upgradeLabel.fontSize = SmallFontSize;
            var (toggle, toggleLabel) = SceneSetup.CreateButton(root, "ToggleButton", topRight, Vector2.zero, ToggleSize, AccentColor);
            Place(toggle, pivot, new Vector2(columnX, cardTop - SideTextSize.y * 2f - DetailGap * 2f - UpgradeSize.y));
            toggleLabel.fontSize = SmallFontSize;

            SetupUtility.SetReference(view, "countsLabel", counts);
            SetupUtility.SetReference(view, "statusLabel", status);
            SetupUtility.SetReference(view, "detailCard", card);
            SetupUtility.SetReference(view, "levelLabel", level);
            SetupUtility.SetReference(view, "fragmentsLabel", fragments);
            SetupUtility.SetReference(view, "upgradeButton", upgrade);
            SetupUtility.SetReference(view, "upgradeLabel", upgradeLabel);
            SetupUtility.SetReference(view, "toggleButton", toggle);
            SetupUtility.SetReference(view, "toggleLabel", toggleLabel);
        }

        private static void Place(Button button, Vector2 pivot, Vector2 position)
        {
            var rect = (RectTransform)button.transform;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
        }

        private static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Localize(TMP_Text label, string key)
        {
            SetupUtility.SetString(label.gameObject.AddComponent<LocalizedText>(), "key", key);
        }
    }
}
