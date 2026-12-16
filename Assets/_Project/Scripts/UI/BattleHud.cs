using System;
using Game.Core.Battle;
using Game.Presentation.Battle;
using Game.Presentation.Bootstrap;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Battle HUD: base HP, wave counter and countdown, "Chiama ondata" with its EXP bonus,
    /// speed and pause buttons, hint line and the end-of-battle panel.
    /// Labels are rewritten only when their value changes (no per-frame string garbage).
    /// </summary>
    public sealed class BattleHud : MonoBehaviour
    {
        private const string BaseHpKey = "hud.baseHp";
        private const string WaveKey = "hud.wave";
        private const string NextWaveKey = "hud.nextWaveIn";
        private const string SpawningKey = "hud.wavesSpawning";
        private const string LastWaveKey = "hud.lastWave";
        private const string CallWaveKey = "hud.callWave";
        private const string SpeedKey = "hud.speed";
        private const string PauseKey = "hud.pause";
        private const string ResumeKey = "hud.resume";
        private const string PausedKey = "hud.paused";
        private const string HintKey = "hud.placeHint";
        private const string PlacingKey = "hud.placing";
        private const string DefeatKey = "battle.defeat";
        private const string VictoryKey = "battle.victory";
        private const string RestartHintKey = "battle.restartHint";

        [SerializeField]
        private BattleBootstrap battle;

        [SerializeField]
        private TMP_Text baseHpLabel;

        [SerializeField]
        private TMP_Text waveLabel;

        [SerializeField]
        private TMP_Text countdownLabel;

        [SerializeField]
        private Button callWaveButton;

        [SerializeField]
        private TMP_Text callWaveLabel;

        [SerializeField]
        private Button speedButton;

        [SerializeField]
        private TMP_Text speedLabel;

        [SerializeField]
        private Button pauseButton;

        [SerializeField]
        private TMP_Text pauseLabel;

        [SerializeField]
        private TMP_Text pausedLabel;

        [SerializeField]
        private TMP_Text hintLabel;

        [SerializeField]
        private GameObject endPanel;

        [SerializeField]
        private TMP_Text endTitle;

        [SerializeField]
        private TMP_Text endHint;

        private GameRoot _root;
        private IDisposable[] _subscriptions;
        private int _shownWave = -1;
        private int _shownCountdown = -1;
        private int _shownBonus = -1;
        private WavePhase _shownPhase = (WavePhase)(-1);

        private void OnEnable()
        {
            _root = GameRoot.FindOrCreate();
            SetActive(endPanel, false);
            SetActive(pausedLabel != null ? pausedLabel.gameObject : null, false);
            SetText(hintLabel, HintKey);

            _subscriptions = new[]
            {
                _root.Events.Subscribe<BaseHealthChanged>(OnBaseHealthChanged),
                _root.Events.Subscribe<BattleEnded>(OnBattleEnded),
                _root.Events.Subscribe<GameSpeedChanged>(OnGameSpeedChanged),
                _root.Events.Subscribe<PlacementModeChanged>(e => SetText(hintLabel, e.Active ? PlacingKey : HintKey)),
            };

            AddListener(callWaveButton, OnCallWaveClicked);
            AddListener(speedButton, OnSpeedClicked);
            AddListener(pauseButton, OnPauseClicked);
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

            RemoveListener(callWaveButton, OnCallWaveClicked);
            RemoveListener(speedButton, OnSpeedClicked);
            RemoveListener(pauseButton, OnPauseClicked);
        }

        private void Update()
        {
            var session = battle != null ? battle.Session : null;
            if (session == null)
            {
                return;
            }

            var waves = session.Waves;
            if (waves.WavesStarted != _shownWave && waveLabel != null)
            {
                _shownWave = waves.WavesStarted;
                waveLabel.text = _root.Strings.Format(WaveKey, Math.Max(1, _shownWave), waves.TotalWaves);
            }

            UpdateCountdown(waves);

            var canCall = waves.CanCallEarly && !session.IsOver;
            if (callWaveButton != null && callWaveButton.gameObject.activeSelf != canCall)
            {
                callWaveButton.gameObject.SetActive(canCall);
            }

            if (canCall && waves.EarlyCallBonus != _shownBonus && callWaveLabel != null)
            {
                _shownBonus = waves.EarlyCallBonus;
                callWaveLabel.text = _root.Strings.Format(CallWaveKey, _shownBonus);
            }
        }

        private void UpdateCountdown(WaveService waves)
        {
            if (countdownLabel == null)
            {
                return;
            }

            if (waves.Phase == WavePhase.Countdown)
            {
                var seconds = Mathf.CeilToInt(waves.CountdownRemaining);
                if (_shownPhase != WavePhase.Countdown || seconds != _shownCountdown)
                {
                    _shownCountdown = seconds;
                    countdownLabel.text = _root.Strings.Format(NextWaveKey, seconds);
                }
            }
            else if (_shownPhase != waves.Phase)
            {
                countdownLabel.text = _root.Strings.Get(waves.Phase == WavePhase.Finished ? LastWaveKey : SpawningKey);
            }

            _shownPhase = waves.Phase;
        }

        private void OnCallWaveClicked()
        {
            if (battle != null)
            {
                battle.CallNextWave();
            }
        }

        private void OnSpeedClicked()
        {
            if (battle != null)
            {
                battle.CycleSpeed();
            }
        }

        private void OnPauseClicked()
        {
            if (battle != null)
            {
                battle.TogglePause();
            }
        }

        private void OnBaseHealthChanged(BaseHealthChanged e)
        {
            if (baseHpLabel != null)
            {
                baseHpLabel.text = _root.Strings.Format(BaseHpKey, e.Current, e.Max);
            }
        }

        private void OnGameSpeedChanged(GameSpeedChanged e)
        {
            if (speedLabel != null)
            {
                speedLabel.text = _root.Strings.Format(SpeedKey, e.Speed);
            }

            SetText(pauseLabel, e.Paused ? ResumeKey : PauseKey);
            if (pausedLabel != null)
            {
                pausedLabel.text = _root.Strings.Get(PausedKey);
                pausedLabel.gameObject.SetActive(e.Paused);
            }
        }

        private void OnBattleEnded(BattleEnded e)
        {
            SetActive(endPanel, true);
            SetText(endTitle, e.Outcome == BattleOutcome.Victory ? VictoryKey : DefeatKey);
            SetText(endHint, RestartHintKey);
            SetActive(callWaveButton != null ? callWaveButton.gameObject : null, false);
        }

        private void SetText(TMP_Text label, string key)
        {
            if (label != null)
            {
                label.text = _root.Strings.Get(key);
            }
        }

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.AddListener(action);
            }
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
            {
                button.onClick.RemoveListener(action);
            }
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null)
            {
                target.SetActive(active);
            }
        }
    }
}
