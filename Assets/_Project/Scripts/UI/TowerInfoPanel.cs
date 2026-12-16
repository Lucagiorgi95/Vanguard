using System;
using Game.Core.Combat;
using Game.Core.Towers;
using Game.Presentation.Battle;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Details of the selected tower and the button that cycles its target priority.</summary>
    public sealed class TowerInfoPanel : MonoBehaviour
    {
        private const string LevelKey = "tower.panel.level";
        private const string StatsKey = "tower.panel.stats";
        private const string PriorityKey = "tower.panel.priority";
        private const string MergeKey = "tower.panel.merge";
        private const string MaxLevelKey = "tower.panel.maxLevel";
        private const int PriorityCount = 4;

        [SerializeField]
        private GameObject panel;

        [SerializeField]
        private TMP_Text nameLabel;

        [SerializeField]
        private TMP_Text levelLabel;

        [SerializeField]
        private TMP_Text statsLabel;

        [SerializeField]
        private TMP_Text descriptionLabel;

        [SerializeField]
        private TMP_Text mergeHintLabel;

        [SerializeField]
        private Button priorityButton;

        [SerializeField]
        private TMP_Text priorityLabel;

        private GameRoot _root;
        private IDisposable[] _subscriptions;
        private Tower _tower;

        private void OnEnable()
        {
            _root = GameRoot.FindOrCreate();
            Hide();
            _subscriptions = new[]
            {
                _root.Events.Subscribe<TowerSelected>(e => Show(e.Tower)),
                _root.Events.Subscribe<TowerSelectionCleared>(_ => Hide()),
                _root.Events.Subscribe<TowerLevelChanged>(e => Refresh(e.Tower)),
                _root.Events.Subscribe<UpgradeApplied>(_ => Refresh(_tower)),
            };
            if (priorityButton != null)
            {
                priorityButton.onClick.AddListener(CyclePriority);
            }
        }

        private void OnDisable()
        {
            if (_subscriptions != null)
            {
                foreach (var subscription in _subscriptions)
                {
                    subscription.Dispose();
                }

                _subscriptions = null;
            }

            if (priorityButton != null)
            {
                priorityButton.onClick.RemoveListener(CyclePriority);
            }
        }

        private static string PriorityNameKey(TargetPriority priority)
        {
            switch (priority)
            {
                case TargetPriority.Last: return "tower.priority.last";
                case TargetPriority.Strongest: return "tower.priority.strongest";
                case TargetPriority.Closest: return "tower.priority.closest";
                default: return "tower.priority.first";
            }
        }

        private void Show(Tower tower)
        {
            _tower = tower;
            var stats = tower.Stats;
            var strings = _root.Strings;
            nameLabel.text = strings.Get(tower.Definition.NameKey);
            levelLabel.text = strings.Format(LevelKey, tower.Level);
            statsLabel.text = strings.Format(StatsKey, stats.Damage, stats.Range, stats.ShotsPerSecond);
            if (mergeHintLabel != null)
            {
                mergeHintLabel.text = tower.Level >= tower.MaxLevel ? strings.Get(MaxLevelKey) : strings.Format(MergeKey, tower.Level);
            }
            if (descriptionLabel != null)
            {
                descriptionLabel.text = strings.Get(tower.Definition.DescriptionKey);
            }

            RefreshPriority();
            panel.SetActive(true);
        }

        private void Refresh(Tower tower)
        {
            if (tower != null && tower == _tower)
            {
                Show(tower);
            }
        }

        private void Hide()
        {
            _tower = null;
            if (panel != null)
            {
                panel.SetActive(false);
            }
        }

        private void CyclePriority()
        {
            if (_tower == null)
            {
                return;
            }

            _tower.Priority = (TargetPriority)(((int)_tower.Priority + 1) % PriorityCount);
            RefreshPriority();
        }

        private void RefreshPriority()
        {
            priorityLabel.text = _root.Strings.Format(PriorityKey, _root.Strings.Get(PriorityNameKey(_tower.Priority)));
        }
    }
}
