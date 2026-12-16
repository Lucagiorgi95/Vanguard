using Game.Core.Data;
using Game.Core.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>One card of the level-up offer.</summary>
    public sealed class CardView : MonoBehaviour
    {
        private const float PercentScale = 100f;

        [SerializeField]
        private Button button;

        [SerializeField]
        private Image frame;

        [SerializeField]
        private Image rarityStripe;

        [SerializeField]
        private TMP_Text nameLabel;

        [SerializeField]
        private TMP_Text typeLabel;

        [SerializeField]
        private TMP_Text rarityLabel;

        [SerializeField]
        private TMP_Text descriptionLabel;

        [SerializeField]
        private TMP_Text footerLabel;

        public Button Button => button;

        public static string TypeKey(CardType type)
        {
            switch (type)
            {
                case CardType.Upgrade: return "card.type.upgrade";
                case CardType.Path: return "card.type.path";
                default: return "card.type.structure";
            }
        }

        public static string RarityKey(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare: return "card.rarity.rare";
                case CardRarity.Epic: return "card.rarity.epic";
                case CardRarity.Legendary: return "card.rarity.legendary";
                default: return "card.rarity.common";
            }
        }

        public void Show(CardDefinition card, LocalizationService strings, string footer, Color rarityColor, Color typeColor)
        {
            nameLabel.text = strings.Get(card.NameKey);
            typeLabel.text = strings.Get(TypeKey(card.Type));
            typeLabel.color = typeColor;
            rarityLabel.text = strings.Get(RarityKey(card.Rarity));
            rarityLabel.color = rarityColor;
            rarityStripe.color = rarityColor;
            descriptionLabel.text = Description(card, strings);
            footerLabel.text = footer ?? string.Empty;
            gameObject.SetActive(true);
        }

        /// <summary>Upgrade cards: {0} = bonus in %. Path cards: {0} = extra road cells, {1} = cells of the stretch.</summary>
        private static string Description(CardDefinition card, LocalizationService strings)
        {
            if (card.Upgrade != null)
            {
                return strings.Format(card.DescriptionKey, card.Upgrade.Value * PercentScale);
            }

            if (card.Path != null)
            {
                return strings.Format(card.DescriptionKey, card.Path.ExtraLength, card.Path.Span);
            }

            return strings.Get(card.DescriptionKey);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void Reset()
        {
            button = GetComponent<Button>();
            frame = GetComponent<Image>();
        }
    }
}
