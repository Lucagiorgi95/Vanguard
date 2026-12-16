using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Fills a TextMeshPro label with a string from strings_it.json.</summary>
    [RequireComponent(typeof(TMP_Text))]
    public sealed class LocalizedText : MonoBehaviour
    {
        [SerializeField]
        private string key = string.Empty;

        public string Key
        {
            get => key;
            set
            {
                key = value;
                Refresh();
            }
        }

        private void Start()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (!isActiveAndEnabled || string.IsNullOrEmpty(key))
            {
                return;
            }

            GetComponent<TMP_Text>().text = GameRoot.FindOrCreate().Strings.Get(key);
        }
    }
}
