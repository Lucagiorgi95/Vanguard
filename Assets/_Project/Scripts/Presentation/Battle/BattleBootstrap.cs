using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Collection;
using Game.Core.Data;
using Game.Core.Grid;
using Game.Core.Randomness;
using Game.Presentation.Art;
using Game.Presentation.Bootstrap;
using Game.Presentation.CameraControl;
using Game.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// Wires the Battle scene: builds the session for the chosen map, the views and the camera,
    /// owns the game clock (speed x1/x2/x3, pause) and forwards scaled frame time to the simulation.
    /// The simulation also waits while the player chooses or places a card (D13).
    /// The battle uses the active deck of the profile and its card levels; at the end it grants the rewards
    /// (coins, fragments, best stars) and saves the profile.
    /// </summary>
    public sealed class BattleBootstrap : MonoBehaviour
    {
        /// <summary>Long frames are split into steps of at most this many seconds (x3 speed stays stable).</summary>
        private const float MaxSimulationStep = 1f / 30f;

        private const string SeedArgument = "-seed";

        // Dev helpers for automated checks: -devTowers "x,y[,level[,towerId]];x,y" places towers (default: the debug
        // test tower), -devCallWave starts wave 1. -devSpeed i: speed step i (0 = x1).
        private const string DevTowersArgument = "-devTowers";
        private const string DevCallWaveArgument = "-devCallWave";
        private const string DevAutoPlayArgument = "-devAutoPlay";
        private const string DevPathsArgument = "-devPaths";
        private const string DevSpeedArgument = "-devSpeed";

        // Cells scanned around a candidate cell by the auto-player (roughly a tower's range).
        private const int DevAutoPlayReach = 2;

        private bool _devAutoPlay;

        [SerializeField]
        private ModelRegistry modelRegistry;

        [SerializeField]
        private BattleVisuals visuals;

        [SerializeField]
        private BattleCameraController cameraController;

        [SerializeField]
        [Tooltip("Map to load. Empty = first map of the first chapter.")]
        private string mapId = string.Empty;

        private GameRoot _root;
        private BattleSession _session;
        private GameInputActions _input;
        private PrefabPool _pool;
        private EnemyViewPresenter _enemyViews;
        private TowerViewPresenter _towerViews;
        private ProjectileViewPresenter _projectileViews;
        private BattleEffectsPresenter _effects;
        private PlacementController _placement;
        private GridView _gridView;
        private int _speedIndex;
        private bool _paused;
        private IDisposable _endSubscription;

        public BattleSession Session => _session;

        public PlacementController Placement => _placement;

        public float Speed => _root != null ? _root.Data.Config.GameSpeed.Steps[_speedIndex] : 1f;

        public bool IsPaused => _paused;

        /// <summary>True while the simulation advances (not paused, not placing, battle not over).</summary>
        public bool IsRunning => _session != null && !_paused && !_session.IsOver && !_session.IsWaitingForPlayer;

        public void CycleSpeed()
        {
            _speedIndex = (_speedIndex + 1) % _root.Data.Config.GameSpeed.Steps.Count;
            PublishClock();
        }

        public void TogglePause()
        {
            _paused = !_paused;
            PublishClock();
        }

        /// <summary>Keys 1-2 and the HUD ability buttons.</summary>
        public void BeginAbility(int slot)
        {
            _placement?.BeginAbility(slot);
        }

        public void ReturnToMenu()
        {
            SceneManager.LoadScene(SceneNames.MainMenu);
        }

        public void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>"Chiama ondata": starts the next wave now. Returns the bonus EXP or -1.</summary>
        public int CallNextWave()
        {
            if (_session == null || _session.IsOver)
            {
                return -1;
            }

            return _session.Waves.CallNextWaveEarly();
        }

        private void Start()
        {
            _root = GameRoot.FindOrCreate();
            if (!_root.IsReady)
            {
                Debug.LogError("[Battle] Cannot start: game data has errors (see [Data] messages).");
                enabled = false;
                return;
            }

            if (modelRegistry == null || visuals == null || cameraController == null || cameraController.TargetCamera == null)
            {
                Debug.LogError("[Battle] Missing references on BattleBootstrap: run Tools/Setup/Run All.");
                enabled = false;
                return;
            }

            var map = ResolveMap(_root.Data);
            if (map == null)
            {
                Debug.LogError($"[Battle] Map '{mapId}' not found in chapters.json.");
                enabled = false;
                return;
            }

            var seed = ResolveSeed();
            var random = new SeededRandom(seed);
            _session = new BattleSession(_root.Data, map, _root.Events, random, ResolveDeck(), _root.Profile.Levels);
            _endSubscription = _root.Events.Subscribe<BattleEnded>(e => GrantRewards(e.Outcome, map.Id, random));
            _input = new GameInputActions();
            _input.Enable();

            var world = new GameObject("World").transform;
            _gridView = new GridView(_session.Grid, _session.Paths, _root.Data.Config.Tiles, modelRegistry, _root.Events, world);
            var pooled = CreateChild("Pooled", world);
            _pool = new PrefabPool(modelRegistry, pooled);

            var viewCamera = cameraController.TargetCamera;
            _enemyViews = new EnemyViewPresenter(_session.Enemies, _session.Grid, _session.Paths, _root.Events, _pool, visuals, viewCamera, CreateChild("Enemies", world));
            _towerViews = new TowerViewPresenter(_root.Events, _pool, _session.Enemies, visuals, CreateChild("Towers", world));
            _projectileViews = new ProjectileViewPresenter(_root.Events, _pool, visuals, CreateChild("Projectiles", world));
            _effects = new BattleEffectsPresenter(_root.Events, visuals, viewCamera, CreateChild("Effects", world), WorldMapping.ToWorld(_session.Routes.BaseCell));
            _placement = new PlacementController(
                _session, _root.Events, _input, viewCamera, _pool, visuals, CreateChild("Placement", world));

            ConfigureCamera(map);
            _session.Start();
            PublishClock();
            ApplyDevArguments();
            Debug.Log($"[Battle] Map '{map.Id}' {map.Width}x{map.Height} ready; base HP {_session.Base.Max}; "
                      + $"{_session.Waves.TotalWaves} waves; seed {seed}.");
        }

        private void Update()
        {
            if (_session == null)
            {
                return;
            }

            if (_input.Restart.WasPressedThisFrame())
            {
                Restart();
                return;
            }

            if (_input.Ability1.WasPressedThisFrame())
            {
                BeginAbility(0);
            }

            if (_input.Ability2.WasPressedThisFrame())
            {
                BeginAbility(1);
            }

            if (_input.Pause.WasPressedThisFrame())
            {
                TogglePause();
            }

            if (_devAutoPlay)
            {
                TickDevAutoPlay();
            }

            _placement.Tick();

            var running = IsRunning;
            var frameTime = Time.deltaTime;
            if (running)
            {
                var remaining = frameTime * Speed;
                while (remaining > 0f && !_session.IsOver)
                {
                    var step = Mathf.Min(remaining, MaxSimulationStep);
                    _session.Tick(step);
                    remaining -= step;
                }
            }

            _enemyViews.Sync();
            _projectileViews.Sync();
            _towerViews.Sync(running ? frameTime * Speed : 0f);
            _effects.Tick(frameTime, running);
        }

        private void OnDestroy()
        {
            _endSubscription?.Dispose();
            _placement?.Dispose();
            _gridView?.Dispose();
            _session?.Dispose();
            _effects?.Dispose();
            _projectileViews?.Dispose();
            _towerViews?.Dispose();
            _enemyViews?.Dispose();
            _pool?.Dispose();
            _input?.Dispose();
        }

        /// <summary>The profile's active deck, or the starter deck if it cannot be played.</summary>
        private IReadOnlyList<CardDefinition> ResolveDeck()
        {
            var profile = _root.Profile;
            var problems = profile.ProblemsOf(profile.ActiveDeck);
            if (problems.Count == 0)
            {
                return profile.CardsOf(profile.ActiveDeck);
            }

            Debug.LogWarning($"[Battle] Deck '{profile.ActiveDeck.Name}' cannot be played ({problems[0]}): using the starter deck.");
            return BattleSession.StarterDeck(_root.Data);
        }

        private void GrantRewards(BattleOutcome outcome, string mapId, IGameRandom random)
        {
            var rewards = RewardCalculator.Compute(
                outcome, _session.Base.Current, _session.Base.Max, mapId, _session.Deck, _root.Data.Config.Rewards, random);
            _root.Profile.ApplyRewards(rewards);
            _root.SaveProfile();
            _root.Events.Publish(new BattleRewardsGranted { Rewards = rewards });
            Debug.Log($"[Battle] {outcome}: {rewards.Stars} stars, +{rewards.Coins} coins, {rewards.Fragments.Count} cards got fragments.");
        }

        private void ApplyDevArguments()
        {
            if (DevCommandLine.TryGetValue(DevTowersArgument, out var towers))
            {
                Game.Core.Towers.Tower last = null;
                foreach (var entry in towers.Split(';'))
                {
                    var parts = entry.Split(',');
                    if (parts.Length < 2 || !int.TryParse(parts[0], out var x) || !int.TryParse(parts[1], out var y))
                    {
                        continue;
                    }

                    var level = parts.Length > 2 && int.TryParse(parts[2], out var parsed) ? parsed : 1;
                    var towerId = parts.Length > 3 ? parts[3].Trim() : _root.Data.Config.Debug.TestTowerId;
                    var cell = new GridCoord(x, y);
                    if (_root.Data.Towers.ContainsKey(towerId) && _session.Build.CanPlace(cell) == Game.Core.Towers.PlacementResult.Ok)
                    {
                        last = _session.Build.Place(towerId, level, cell);
                    }
                }

                if (last != null)
                {
                    _placement.SelectTower(last);
                }
            }

            if (DevCommandLine.TryGetValue(DevPathsArgument, out var pathCards))
            {
                foreach (var id in pathCards.Split(','))
                {
                    if (_root.Data.Cards.TryGetValue(id.Trim(), out var card) && card.Type == Game.Core.Data.CardType.Path)
                    {
                        var plan = BestPathPlan(card);
                        if (plan != null)
                        {
                            _session.Paths.Apply(plan);
                        }
                    }
                }
            }

            _devAutoPlay = DevCommandLine.TryGetValue(DevAutoPlayArgument, out _);
            if (DevCommandLine.TryGetValue(DevSpeedArgument, out var speedText) && int.TryParse(speedText, out var speedIndex))
            {
                _speedIndex = Mathf.Clamp(speedIndex, 0, _root.Data.Config.GameSpeed.Steps.Count - 1);
                PublishClock();
            }

            if (DevCommandLine.TryGetValue(DevCallWaveArgument, out _))
            {
                _session.Waves.CallNextWaveEarly();
            }
        }

        /// <summary>
        /// Dev helper for unattended runs: uses abilities as soon as they are ready (on the first enemy), takes the first card of every offer and plays Structure cards on
        /// an existing tower of the same type if possible, else on the free cell with the most road around it;
        /// Path cards go where they lengthen the road the most.
        /// </summary>
        private void TickDevAutoPlay()
        {
            var cards = _session.Cards;
            var abilities = _session.Abilities;
            for (var slot = 0; slot < abilities.Slots.Count; slot++)
            {
                if (abilities.CanUse(slot) && _session.Enemies.Active.Count > 0)
                {
                    _session.UseAbility(slot, _session.Enemies.Active[0].Position);
                }
            }

            if (cards.HasOffer)
            {
                cards.Choose(0);
            }

            if (cards.PlacingCard == null)
            {
                return;
            }

            if (cards.PlacingCard.Type == Game.Core.Data.CardType.Path)
            {
                var bestPlan = BestPathPlan(cards.PlacingCard);
                if (bestPlan == null || !cards.PlayPath(bestPlan))
                {
                    cards.StashPlacingCard();
                }

                return;
            }

            var grid = _session.Grid;
            var best = new GridCoord(-1, -1);
            var bestScore = -1;
            for (var y = 0; y < grid.Height; y++)
            {
                for (var x = 0; x < grid.Width; x++)
                {
                    var cell = new GridCoord(x, y);
                    var result = cards.CheckPlay(cell);
                    if (result == Game.Core.Cards.CardPlayResult.Invalid)
                    {
                        continue;
                    }

                    var score = result == Game.Core.Cards.CardPlayResult.Upgraded ? int.MaxValue : RoadAround(cell);
                    if (score > bestScore)
                    {
                        best = cell;
                        bestScore = score;
                    }
                }
            }

            if (bestScore >= 0)
            {
                cards.Play(best);
            }
        }

        /// <summary>The placement that lengthens the road the most (the first one on ties), or null.</summary>
        private Game.Core.Paths.PathPlan BestPathPlan(Game.Core.Data.CardDefinition card)
        {
            Game.Core.Paths.PathPlan best = null;
            foreach (var plan in _session.Paths.FindPlacements(card))
            {
                if (best == null || plan.LengthGain > best.LengthGain)
                {
                    best = plan;
                }
            }

            return best;
        }

        private int RoadAround(GridCoord center)
        {
            var count = 0;
            for (var dy = -DevAutoPlayReach; dy <= DevAutoPlayReach; dy++)
            {
                for (var dx = -DevAutoPlayReach; dx <= DevAutoPlayReach; dx++)
                {
                    var cell = new GridCoord(center.X + dx, center.Y + dy);
                    if (_session.Grid.InBounds(cell) && _session.Grid.IsWalkable(cell))
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private static Transform CreateChild(string childName, Transform parent)
        {
            var child = new GameObject(childName).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static int ResolveSeed()
        {
            if (DevCommandLine.TryGetValue(SeedArgument, out var value) && int.TryParse(value, out var seed))
            {
                return seed;
            }

            return Environment.TickCount;
        }

        private void PublishClock()
        {
            _root.Events.Publish(new GameSpeedChanged { Speed = Speed, Paused = _paused });
        }

        private MapDefinition ResolveMap(GameData data)
        {
            if (string.IsNullOrEmpty(mapId))
            {
                return data.FirstMap;
            }

            return data.Maps.TryGetValue(mapId, out var map) ? map : null;
        }

        private void ConfigureCamera(MapDefinition map)
        {
            var max = WorldMapping.ToWorld(new GridCoord(map.Width - 1, map.Height - 1));
            var center = max * 0.5f;
            cameraController.Configure(
                _root.Data.Config.Camera,
                _input,
                center,
                Vector2.zero,
                new Vector2(max.x, max.z));
        }
    }
}
