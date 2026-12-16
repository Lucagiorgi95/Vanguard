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
            descriptionLabel.text = card.Upgrade != null
                ? strings.Format(card.DescriptionKey, card.Upgrade.Value * PercentScale)
                : strings.Get(card.DescriptionKey);
            footerLabel.text = footer ?? string.Empty;
            gameObject.SetActive(true);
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
