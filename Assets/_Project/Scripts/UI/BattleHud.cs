using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Cards;
using Game.Core.Data;
using Game.Core.Progression;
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
        private const string PlacingNoReserveKey = "hud.placingNoReserve";
        private const string PlacingPathKey = "hud.placingPath";
        private const string PlacingPathNoReserveKey = "hud.placingPathNoReserve";
        private const string LevelKey = "hud.level";
        private const string ExpKey = "hud.exp";
        private const string ReserveKey = "hud.reserve";
        private const string ReserveEmptyKey = "hud.reserveEmpty";
        private const string DefeatKey = "battle.defeat";
        private const string VictoryKey = "battle.victory";
        private const string RestartHintKey = "battle.restartHint";
        private const string RewardsKey = "battle.rewards";
        private const string FragmentsKey = "battle.fragments";
        private const string FragmentEntryKey = "battle.fragmentEntry";
        private const string StarsKey = "battle.stars";
        private const string MenuKey = "battle.menu";
        private const string RetryKey = "battle.retry";
        private const string NextMapKey = "battle.nextMap";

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
        private TMP_Text levelLabel;

        [SerializeField]
        private TMP_Text expLabel;

        [SerializeField]
        [Tooltip("Fill of the EXP bar: its right anchor follows the progress.")]
        private RectTransform expFill;

        [SerializeField]
        private Button reserveButton;

        [SerializeField]
        private TMP_Text reserveLabel;

        [SerializeField]
        private GameObject endPanel;

        [SerializeField]
        private TMP_Text endTitle;

        [SerializeField]
        private TMP_Text endHint;

        [SerializeField]
        private TMP_Text endStars;

        [SerializeField]
        private TMP_Text endRewards;

        [SerializeField]
        private Button menuButton;

        [SerializeField]
        private TMP_Text menuLabel;

        [SerializeField]
        private Button retryButton;

        [SerializeField]
        private TMP_Text retryLabel;

        [SerializeField]
        private Button nextMapButton;

        [SerializeField]
        private TMP_Text nextMapLabel;

        [SerializeField]
        [Tooltip("Boss health bar, shown while a boss is alive.")]
        private GameObject bossBar;

        [SerializeField]
        private TMP_Text bossName;

        [SerializeField]
        [Tooltip("Fill of the boss bar: its right anchor follows the boss health.")]
        private RectTransform bossFill;

        private GameRoot _root;
        private IDisposable[] _subscriptions;
        private Enemy _shownBoss;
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
                _root.Events.Subscribe<CardPlacementChanged>(OnCardPlacementChanged),
                _root.Events.Subscribe<ExperienceChanged>(OnExperienceChanged),
                _root.Events.Subscribe<CardReserveChanged>(e => ShowReserve(e.Reserve)),
                _root.Events.Subscribe<BattleStarted>(e => ShowReserve(e.Session.Cards.Reserve)),
                _root.Events.Subscribe<BattleRewardsGranted>(e => ShowRewards(e.Rewards)),
            };

            AddListener(callWaveButton, OnCallWaveClicked);
            AddListener(speedButton, OnSpeedClicked);
            AddListener(pauseButton, OnPauseClicked);
            AddListener(reserveButton, OnReserveClicked);
            AddListener(menuButton, OnMenuClicked);
            AddListener(retryButton, OnRetryClicked);
            AddListener(nextMapButton, OnNextMapClicked);
            SetActive(bossBar, false);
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
            RemoveListener(reserveButton, OnReserveClicked);
            RemoveListener(menuButton, OnMenuClicked);
            RemoveListener(retryButton, OnRetryClicked);
            RemoveListener(nextMapButton, OnNextMapClicked);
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
            UpdateBossBar(session);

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

        /// <summary>Shows the first live boss (name and health), hides the bar when there is none.</summary>
        private void UpdateBossBar(BattleSession session)
        {
            if (bossBar == null)
            {
                return;
            }

            Enemy boss = null;
            foreach (var enemy in session.Enemies.Active)
            {
                if (enemy.IsAlive && enemy.IsBoss && !session.IsOver)
                {
                    boss = enemy;
                    break;
                }
            }

            if (bossBar.activeSelf != (boss != null))
            {
                bossBar.SetActive(boss != null);
            }

            if (boss == null)
            {
                _shownBoss = null;
                return;
            }

            if (boss != _shownBoss && bossName != null)
            {
                _shownBoss = boss;
                bossName.text = _root.Strings.Get(boss.Definition.NameKey);
            }

            if (bossFill != null)
            {
                var fraction = boss.MaxHp > 0f ? Mathf.Clamp01(boss.Hp / boss.MaxHp) : 0f;
                bossFill.anchorMax = new Vector2(fraction, bossFill.anchorMax.y);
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

        private void OnReserveClicked()
        {
            if (battle != null && battle.Session != null)
            {
                battle.Session.Cards.TakeFromReserve(0);
            }
        }

        private void OnMenuClicked()
        {
            if (battle != null)
            {
                battle.ReturnToMenu();
            }
        }

        private void OnNextMapClicked()
        {
            if (battle != null)
            {
                battle.PlayNextMap();
            }
        }

        private void OnRetryClicked()
        {
            if (battle != null)
            {
                battle.Restart();
            }
        }

        private void OnCardPlacementChanged(CardPlacementChanged e)
        {
            if (hintLabel == null)
            {
                return;
            }

            if (e.Card == null)
            {
                hintLabel.text = _root.Strings.Get(HintKey);
                return;
            }

            var canStash = battle != null && battle.Session != null && battle.Session.Cards.CanStash;
            var isPath = e.Card.Type == CardType.Path;
            var key = isPath
                ? (canStash ? PlacingPathKey : PlacingPathNoReserveKey)
                : (canStash ? PlacingKey : PlacingNoReserveKey);
            hintLabel.text = _root.Strings.Format(key, _root.Strings.Get(e.Card.NameKey));
        }

        private void OnExperienceChanged(ExperienceChanged e)
        {
            if (levelLabel != null)
            {
                levelLabel.text = _root.Strings.Format(LevelKey, e.Level);
            }

            if (expLabel != null)
            {
                expLabel.text = _root.Strings.Format(ExpKey, e.ExpIntoLevel, e.ExpForNextLevel);
            }

            if (expFill != null)
            {
                var fraction = e.ExpForNextLevel > 0 ? Mathf.Clamp01((float)e.ExpIntoLevel / e.ExpForNextLevel) : 0f;
                expFill.anchorMax = new Vector2(fraction, expFill.anchorMax.y);
            }
        }

        private void ShowReserve(IReadOnlyList<CardDefinition> reserve)
        {
            if (reserveButton == null)
            {
                return;
            }

            var slots = battle != null && battle.Session != null ? battle.Session.Cards.ReserveSlots : 0;
            reserveButton.gameObject.SetActive(slots > 0);
            reserveButton.interactable = reserve.Count > 0;
            if (reserveLabel != null)
            {
                reserveLabel.text = reserve.Count > 0
                    ? _root.Strings.Format(ReserveKey, _root.Strings.Get(reserve[0].NameKey))
                    : _root.Strings.Get(ReserveEmptyKey);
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
            SetText(menuLabel, MenuKey);
            SetText(retryLabel, RetryKey);
            SetText(nextMapLabel, NextMapKey);
            var hasNext = e.Outcome == BattleOutcome.Victory && battle != null && battle.NextMap != null;
            SetActive(nextMapButton != null ? nextMapButton.gameObject : null, hasNext);
            SetActive(bossBar, false);
            SetActive(callWaveButton != null ? callWaveButton.gameObject : null, false);
        }

        private void ShowRewards(Game.Core.Collection.BattleRewards rewards)
        {
            if (endStars != null)
            {
                endStars.text = _root.Strings.Format(StarsKey, rewards.Stars);
            }

            if (endRewards == null)
            {
                return;
            }

            var text = new System.Text.StringBuilder(_root.Strings.Format(RewardsKey, rewards.Coins, _root.Profile.Coins));
            if (rewards.Fragments.Count > 0)
            {
                text.Append('\n').Append(_root.Strings.Get(FragmentsKey));
                foreach (var pair in rewards.Fragments)
                {
                    var name = _root.Data.Cards.TryGetValue(pair.Key, out var card) ? _root.Strings.Get(card.NameKey) : pair.Key;
                    text.Append('\n').Append(_root.Strings.Format(FragmentEntryKey, name, pair.Value));
                }
            }

            endRewards.text = text.ToString();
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
