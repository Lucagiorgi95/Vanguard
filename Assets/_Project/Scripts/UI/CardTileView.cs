using System;
using Game.Core.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A small card of the collection grid: type colour, name, level, "in deck" mark, selection frame.</summary>
    public sealed class CardTileView : MonoBehaviour
    {
        [SerializeField]
        private Button button;

        [SerializeField]
        private Image typeStripe;

        [SerializeField]
        private Image rarityStripe;

        [SerializeField]
        private TMP_Text nameLabel;

        [SerializeField]
        private TMP_Text infoLabel;

        [SerializeField]
        private GameObject inDeckMark;

        [SerializeField]
        private GameObject selectedFrame;

        public Button Button => button;

        public CardDefinition Card { get; private set; }

        public void Bind(CardDefinition card, string cardName, Color typeColor, Color rarityColor)
        {
            Card = card ?? throw new ArgumentNullException(nameof(card));
            nameLabel.text = cardName;
            typeStripe.color = typeColor;
            rarityStripe.color = rarityColor;
            gameObject.SetActive(true);
        }

        public void Refresh(string info, bool inDeck, bool selected)
        {
            infoLabel.text = info;
            inDeckMark.SetActive(inDeck);
            selectedFrame.SetActive(selected);
        }
    }
}
