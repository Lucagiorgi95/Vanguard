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

        [Header("Colours")]
        [SerializeField]
        private Color commonColor = new Color(0.75f, 0.78f, 0.82f);

        [SerializeField]
        private Color rareColor = new Color(0.30f, 0.60f, 1f);

        [SerializeField]
        private Color epicColor = new Color(0.72f, 0.40f, 0.95f);

        [SerializeField]
        private Color legendaryColor = new Color(1f, 0.70f, 0.20f);

        [SerializeField]
        private Color structureColor = new Color(0.95f, 0.75f, 0.35f);

        [SerializeField]
        private Color upgradeColor = new Color(0.45f, 0.90f, 0.55f);

        [SerializeField]
        private Color pathColor = new Color(0.35f, 0.85f, 0.85f);

        [SerializeField]
        private Color abilityColor = new Color(0.95f, 0.45f, 0.40f);

        [SerializeField]
        private Color megaColor = new Color(1f, 0.85f, 0.30f);

        public Button Button => button;

        public static string TypeKey(CardType type)
        {
            switch (type)
            {
                case CardType.Upgrade: return "card.type.upgrade";
                case CardType.Path: return "card.type.path";
                case CardType.Ability: return "card.type.ability";
                case CardType.Mega: return "card.type.mega";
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

        public Color RarityColor(CardRarity rarity)
        {
            switch (rarity)
            {
                case CardRarity.Rare: return rareColor;
                case CardRarity.Epic: return epicColor;
                case CardRarity.Legendary: return legendaryColor;
                default: return commonColor;
            }
        }

        public Color TypeColor(CardType type)
        {
            switch (type)
            {
                case CardType.Upgrade: return upgradeColor;
                case CardType.Path: return pathColor;
                case CardType.Ability: return abilityColor;
                case CardType.Mega: return megaColor;
                default: return structureColor;
            }
        }

        /// <param name="power">Card-level multiplier shown in the description (upgrade bonus, ability strength).</param>
        public void Show(CardDefinition card, LocalizationService strings, string footer, float power = 1f)
        {
            var rarityColor = RarityColor(card.Rarity);
            var typeColor = TypeColor(card.Type);
            nameLabel.text = strings.Get(card.NameKey);
            typeLabel.text = strings.Get(TypeKey(card.Type));
            typeLabel.color = typeColor;
            rarityLabel.text = strings.Get(RarityKey(card.Rarity));
            rarityLabel.color = rarityColor;
            rarityStripe.color = rarityColor;
            descriptionLabel.text = Description(card, strings, power);
            footerLabel.text = footer ?? string.Empty;
            gameObject.SetActive(true);
        }

        /// <summary>
        /// Upgrade: {0} = bonus in %. Path: {0} = extra road cells, {1} = cells of the stretch.
        /// Ability: {0} = damage, boost % or HP, {1} = cooldown, {2} = duration.
        /// </summary>
        public static string Description(CardDefinition card, LocalizationService strings, float power = 1f)
        {
            if (card.Upgrade != null)
            {
                return strings.Format(card.DescriptionKey, card.Upgrade.Value * power * PercentScale);
            }

            if (card.Ability != null)
            {
                return strings.Format(card.DescriptionKey, AbilityAmount(card.Ability) * power, card.Ability.Cooldown, card.Ability.Duration);
            }

            if (card.Path != null)
            {
                return strings.Format(card.DescriptionKey, card.Path.ExtraLength, card.Path.Span);
            }

            return strings.Get(card.DescriptionKey);
        }

        private static float AbilityAmount(AbilityDefinition ability)
        {
            switch (ability.Kind)
            {
                case AbilityKind.TowerBoost: return ability.Value * PercentScale;
                case AbilityKind.RepairBase: return ability.Heal;
                default: return ability.Damage;
            }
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
