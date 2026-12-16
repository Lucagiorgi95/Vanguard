using Game.Core.Battle;
using Game.Core.Data;
using Game.Presentation.Art;
using Game.Presentation.Bootstrap;
using Game.Presentation.CameraControl;
using Game.Presentation.Input;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Presentation.Battle
{
    /// <summary>
    /// Wires the Battle scene: builds the session for the chosen map, draws the grid,
    /// sets up the camera and forwards frame time to the simulation.
    /// M1 also runs a test spawner (one enemy every few seconds), replaced by waves in M2.
    /// </summary>
    public sealed class BattleBootstrap : MonoBehaviour
    {
        [SerializeField]
        private ModelRegistry modelRegistry;

        [SerializeField]
        private BattleCameraController cameraController;

        [SerializeField]
        [Tooltip("Map to load. Empty = first map of the first chapter.")]
        private string mapId = string.Empty;

        private GameRoot _root;
        private BattleSession _session;
        private GameInputActions _input;
        private EnemyViewPresenter _enemyViews;
        private float _testSpawnTimer;

        public BattleSession Session => _session;

        private void Start()
        {
            _root = GameRoot.FindOrCreate();
            if (!_root.IsReady)
            {
                Debug.LogError("[Battle] Cannot start: game data has errors (see [Data] messages).");
                enabled = false;
                return;
            }

            if (modelRegistry == null || cameraController == null)
            {
                Debug.LogError("[Battle] Missing references on BattleBootstrap: run Tools/Setup/Scenes (M1).");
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

            _session = new BattleSession(_root.Data, map, _root.Events);
            _input = new GameInputActions();
            _input.Enable();

            var world = new GameObject("World").transform;
            GridViewBuilder.Build(_session.Grid, _root.Data.Config.Tiles, modelRegistry, world);
            var enemiesRoot = new GameObject("Enemies").transform;
            enemiesRoot.SetParent(world, false);
            _enemyViews = new EnemyViewPresenter(_session.Enemies, _root.Events, modelRegistry, enemiesRoot);

            ConfigureCamera(map);
            _session.Start();
            Debug.Log($"[Battle] Map '{map.Id}' {map.Width}x{map.Height} ready; base HP {_session.Base.Max}.");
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

            var deltaTime = Time.deltaTime;
            if (!_session.IsOver)
            {
                TickTestSpawner(deltaTime);
            }

            _session.Tick(deltaTime);
            _enemyViews.Sync();
        }

        private void OnDestroy()
        {
            _enemyViews?.Dispose();
            _input?.Dispose();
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
            var max = WorldMapping.ToWorld(new Game.Core.Grid.GridCoord(map.Width - 1, map.Height - 1));
            var center = max * 0.5f;
            cameraController.Configure(
                _root.Data.Config.Camera,
                _input,
                center,
                Vector2.zero,
                new Vector2(max.x, max.z));
        }

        /// <summary>Spawns the test enemy at a random spawn every interval (M1 only; waves replace it in M2).</summary>
        private void TickTestSpawner(float deltaTime)
        {
            var debug = _root.Data.Config.Debug;
            _testSpawnTimer -= deltaTime;
            if (_testSpawnTimer > 0f)
            {
                return;
            }

            _testSpawnTimer += debug.TestSpawnIntervalSeconds;
            var spawns = _session.Map.Spawns;
            var spawn = spawns[Random.Range(0, spawns.Count)];
            _session.SpawnEnemy(debug.TestEnemyId, spawn.Id);
        }
    }
}
