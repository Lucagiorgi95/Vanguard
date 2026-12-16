using System;
using Game.Core.Abilities;
using Game.Presentation.Battle;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>One HUD button of an ability: name, key, cooldown shade and seconds left.</summary>
    [Serializable]
    public sealed class AbilityButtonView
    {
        public Button button;
        public TMP_Text nameLabel;
        public TMP_Text keyLabel;

        [Tooltip("Shade over the button while the ability recharges: its top anchor follows the cooldown left.")]
        public RectTransform cooldownShade;

        public TMP_Text cooldownLabel;

        [Tooltip("Outline shown while the ability is being aimed.")]
        public GameObject aimingFrame;

        [NonSerialized]
        public int ShownSeconds = -1;
    }

    /// <summary>
    /// The deck's abilities as HUD buttons (also keys 1-2). A shade empties as the cooldown runs out;
    /// slots the deck does not fill are hidden.
    /// </summary>
    public sealed class AbilityBar : MonoBehaviour
    {
        private const string KeyFormatKey = "hud.abilityKey";

        [SerializeField]
        private BattleBootstrap battle;

        [SerializeField]
        private AbilityButtonView[] buttons = Array.Empty<AbilityButtonView>();

        private GameRoot _root;
        private AbilityService _shown;
        private UnityEngine.Events.UnityAction[] _actions = Array.Empty<UnityEngine.Events.UnityAction>();

        private void OnEnable()
        {
            _root = GameRoot.FindOrCreate();
            _actions = new UnityEngine.Events.UnityAction[buttons.Length];
            for (var i = 0; i < buttons.Length; i++)
            {
                var slot = i;
                _actions[i] = () => OnClicked(slot);
                if (buttons[i].button != null)
                {
                    buttons[i].button.onClick.AddListener(_actions[i]);
                    buttons[i].button.gameObject.SetActive(false);
                }
            }
        }

        private void OnDisable()
        {
            for (var i = 0; i < buttons.Length && i < _actions.Length; i++)
            {
                if (buttons[i].button != null)
                {
                    buttons[i].button.onClick.RemoveListener(_actions[i]);
                }
            }

            _shown = null;
        }

        private void Update()
        {
            var session = battle != null ? battle.Session : null;
            if (session == null)
            {
                return;
            }

            var abilities = session.Abilities;
            if (_shown != abilities)
            {
                _shown = abilities;
                Bind(abilities);
            }

            var aiming = battle.Placement != null ? battle.Placement.TargetingAbility : -1;
            for (var i = 0; i < buttons.Length && i < abilities.Slots.Count; i++)
            {
                Refresh(buttons[i], abilities.Slots[i], session.IsOver || session.IsWaitingForPlayer, aiming == i);
            }
        }

        private void Bind(AbilityService abilities)
        {
            for (var i = 0; i < buttons.Length; i++)
            {
                var view = buttons[i];
                var used = i < abilities.Slots.Count;
                if (view.button != null)
                {
                    view.button.gameObject.SetActive(used);
                }

                if (!used)
                {
                    continue;
                }

                if (view.nameLabel != null)
                {
                    view.nameLabel.text = _root.Strings.Get(abilities.Slots[i].Card.NameKey);
                }

                if (view.keyLabel != null)
                {
                    view.keyLabel.text = _root.Strings.Format(KeyFormatKey, i + 1);
                }

                view.ShownSeconds = -1;
            }
        }

        private static void Refresh(AbilityButtonView view, AbilitySlot slot, bool blocked, bool aiming)
        {
            if (view.cooldownShade != null)
            {
                view.cooldownShade.anchorMax = new Vector2(1f, slot.CooldownFraction);
            }

            var seconds = Mathf.CeilToInt(slot.CooldownLeft);
            if (view.cooldownLabel != null && seconds != view.ShownSeconds)
            {
                view.ShownSeconds = seconds;
                view.cooldownLabel.text = seconds > 0 ? seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
            }

            if (view.button != null)
            {
                view.button.interactable = slot.IsReady && !blocked;
            }

            if (view.aimingFrame != null && view.aimingFrame.activeSelf != aiming)
            {
                view.aimingFrame.SetActive(aiming);
            }
        }

        private void OnClicked(int slot)
        {
            if (battle != null)
            {
                battle.BeginAbility(slot);
            }
        }
    }
}
