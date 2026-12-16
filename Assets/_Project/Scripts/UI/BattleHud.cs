using System;
using Game.Core.Battle;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Battle HUD: base HP and the defeat panel. Driven only by events.</summary>
    public sealed class BattleHud : MonoBehaviour
    {
        private const string BaseHpKey = "hud.baseHp";
        private const string DefeatKey = "battle.defeat";
        private const string RestartHintKey = "battle.restartHint";

        [SerializeField]
        private TMP_Text baseHpLabel;

        [SerializeField]
        private GameObject defeatPanel;

        [SerializeField]
        private TMP_Text defeatTitle;

        [SerializeField]
        private TMP_Text defeatHint;

        private GameRoot _root;
        private IDisposable _healthSubscription;
        private IDisposable _destroyedSubscription;

        private void OnEnable()
        {
            _root = GameRoot.FindOrCreate();
            if (defeatPanel != null)
            {
                defeatPanel.SetActive(false);
            }

            _healthSubscription = _root.Events.Subscribe<BaseHealthChanged>(OnBaseHealthChanged);
            _destroyedSubscription = _root.Events.Subscribe<BaseDestroyed>(OnBaseDestroyed);
        }

        private void OnDisable()
        {
            _healthSubscription?.Dispose();
            _destroyedSubscription?.Dispose();
        }

        private void OnBaseHealthChanged(BaseHealthChanged e)
        {
            if (baseHpLabel != null)
            {
                baseHpLabel.text = _root.Strings.Format(BaseHpKey, e.Current, e.Max);
            }
        }

        private void OnBaseDestroyed(BaseDestroyed e)
        {
            if (defeatPanel == null)
            {
                return;
            }

            defeatPanel.SetActive(true);
            if (defeatTitle != null)
            {
                defeatTitle.text = _root.Strings.Get(DefeatKey);
            }

            if (defeatHint != null)
            {
                defeatHint.text = _root.Strings.Get(RestartHintKey);
            }
        }
    }
}
