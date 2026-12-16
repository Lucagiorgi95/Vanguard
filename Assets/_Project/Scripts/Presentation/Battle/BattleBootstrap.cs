using System;
using Game.Core.Battle;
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
    /// The simulation is also frozen while the player is placing a tower (D13).
    /// </summary>
    public sealed class BattleBootstrap : MonoBehaviour
    {
        /// <summary>Long frames are split into steps of at most this many seconds (x3 speed stays stable).</summary>
        private const float MaxSimulationStep = 1f / 30f;

        private const string SeedArgument = "-seed";

        // Dev helpers for automated checks: -devTowers "x,y[,level];x,y" places test towers, -devCallWave starts wave 1.
        private const string DevTowersArgument = "-devTowers";
        private const string DevCallWaveArgument = "-devCallWave";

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
        private int _speedIndex;
        private bool _paused;

        public BattleSession Session => _session;

        public PlacementController Placement => _placement;

        public float Speed => _root != null ? _root.Data.Config.GameSpeed.Steps[_speedIndex] : 1f;

        public bool IsPaused => _paused;

        /// <summary>True while the simulation advances (not paused, not placing, battle not over).</summary>
        public bool IsRunning => _session != null && !_paused && !_session.IsOver && !_placement.IsPlacing;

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

        /// <summary>"Chiama ondata": starts the next wave now. Returns the bonus EXP or -1.</summary>
        public int CallNextWave()
        {
            if (_session == null || _session.IsOver)
            {
                return -1;
            }

            return _session.Waves.CallNextWaveEarly();
        }

        public void BeginTestTowerPlacement()
        {
            if (_session == null || _session.IsOver)
            {
                return;
            }

            var towerId = _root.Data.Config.Debug.TestTowerId;
            _placement.BeginPlacement(_root.Data.Towers[towerId]);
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
            _session = new BattleSession(_root.Data, map, _root.Events, new SeededRandom(seed));
            _input = new GameInputActions();
            _input.Enable();

            var world = new GameObject("World").transform;
            GridViewBuilder.Build(_session.Grid, _root.Data.Config.Tiles, modelRegistry, world);
            var pooled = CreateChild("Pooled", world);
            _pool = new PrefabPool(modelRegistry, pooled);

            var viewCamera = cameraController.TargetCamera;
            _enemyViews = new EnemyViewPresenter(_session.Enemies, _root.Events, _pool, visuals, viewCamera, CreateChild("Enemies", world));
            _towerViews = new TowerViewPresenter(_root.Events, _pool, _session.Enemies, visuals, CreateChild("Towers", world));
            _projectileViews = new ProjectileViewPresenter(_root.Events, _pool, visuals, CreateChild("Projectiles", world));
            _effects = new BattleEffectsPresenter(_root.Events, visuals, viewCamera, CreateChild("Effects", world));
            _placement = new PlacementController(
                _session.Build, _session.Grid, _root.Events, _input, viewCamera, _pool, visuals, CreateChild("Placement", world));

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
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }

            if (_input.Pause.WasPressedThisFrame())
            {
                TogglePause();
            }

            if (_input.PlaceTestTower.WasPressedThisFrame())
            {
                if (_placement.IsPlacing)
                {
                    _placement.CancelPlacement();
                }
                else
                {
                    BeginTestTowerPlacement();
                }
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
            _placement?.Dispose();
            _effects?.Dispose();
            _projectileViews?.Dispose();
            _towerViews?.Dispose();
            _enemyViews?.Dispose();
            _pool?.Dispose();
            _input?.Dispose();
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
                    var cell = new GridCoord(x, y);
                    if (_session.Build.CanPlace(cell) == Game.Core.Towers.PlacementResult.Ok)
                    {
                        last = _session.Build.Place(_root.Data.Config.Debug.TestTowerId, level, cell);
                    }
                }

                if (last != null)
                {
                    _placement.SelectTower(last);
                }
            }

            if (DevCommandLine.TryGetValue(DevCallWaveArgument, out _))
            {
                _session.Waves.CallNextWaveEarly();
            }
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
