using System;
using System.Collections.Generic;
using Game.Core.Data;
using Game.Core.Events;

namespace Game.Core.Battle
{
    public enum WavePhase
    {
        /// <summary>Counting down to the next wave; it can be called early.</summary>
        Countdown = 0,

        /// <summary>The current wave is still spawning enemies.</summary>
        Spawning = 1,

        /// <summary>Every wave has spawned.</summary>
        Finished = 2,
    }

    public struct WaveStarted : IGameEvent
    {
        /// <summary>1-based wave number.</summary>
        public int Number;

        public int Total;

        /// <summary>True if the player called it before the countdown ended.</summary>
        public bool CalledEarly;

        /// <summary>EXP earned by calling early (collected by the experience system, M3).</summary>
        public int BonusExp;
    }

    public struct WaveSpawningFinished : IGameEvent
    {
        public int Number;
        public bool WasLast;
    }

    /// <summary>
    /// Runs the waves of a map: countdown → spawning → countdown … → finished.
    /// The countdown to wave N+1 starts when wave N has spawned its last enemy, whether or not
    /// its enemies are still alive. Calling a wave early grants floor(seconds skipped × earlyCallExpPerSecond) EXP.
    /// Scaling of wave i (0-based): HP × (1 + hpGrowthPerWave × i) × wave.hpMultiplier, same for speed.
    /// </summary>
    public sealed class WaveService
    {
        private readonly WaveSetDefinition _set;
        private readonly IReadOnlyList<SpawnDefinition> _spawns;
        private readonly GameData _data;
        private readonly EnemyService _enemies;
        private readonly IEventBus _bus;
        private readonly WaveRulesConfig _rules;
        private readonly List<GroupRunner> _runners = new List<GroupRunner>();
        private int _spawnRotation;

        public WaveService(
            WaveSetDefinition set,
            IReadOnlyList<SpawnDefinition> spawns,
            GameData data,
            EnemyService enemies,
            IEventBus bus)
        {
            _set = set ?? throw new ArgumentNullException(nameof(set));
            _spawns = spawns ?? throw new ArgumentNullException(nameof(spawns));
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _enemies = enemies ?? throw new ArgumentNullException(nameof(enemies));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rules = data.Config.Waves;

            Phase = set.Waves.Count > 0 ? WavePhase.Countdown : WavePhase.Finished;
            CountdownRemaining = set.FirstWaveDelay;
        }

        public WaveSetDefinition WaveSet => _set;

        public WavePhase Phase { get; private set; }

        public int TotalWaves => _set.Waves.Count;

        /// <summary>Waves started so far (the 1-based number of the current wave).</summary>
        public int WavesStarted { get; private set; }

        public float CountdownRemaining { get; private set; }

        public bool CanCallEarly => Phase == WavePhase.Countdown;

        /// <summary>EXP the player would get by calling the next wave right now.</summary>
        public int EarlyCallBonus => CanCallEarly ? (int)Math.Floor(CountdownRemaining * _rules.EarlyCallExpPerSecond) : 0;

        public bool AllWavesSpawned => Phase == WavePhase.Finished;

        public void Tick(float deltaTime)
        {
            switch (Phase)
            {
                case WavePhase.Countdown:
                    CountdownRemaining -= deltaTime;
                    if (CountdownRemaining <= 0f)
                    {
                        // The time past zero already counts for the new wave, so spawn timing does not depend on frame rate.
                        var overshoot = -CountdownRemaining;
                        StartNextWave(false, 0);
                        TickSpawning(overshoot);
                    }

                    break;
                case WavePhase.Spawning:
                    TickSpawning(deltaTime);
                    break;
            }
        }

        /// <summary>Starts the next wave now. Returns the bonus EXP, or -1 if no wave can be called.</summary>
        public int CallNextWaveEarly()
        {
            if (!CanCallEarly)
            {
                return -1;
            }

            var bonus = EarlyCallBonus;
            StartNextWave(true, bonus);
            TickSpawning(0f); // The first enemies of the wave appear right away.
            return bonus;
        }

        public static float HpMultiplier(WaveSetDefinition set, int waveIndex)
        {
            return (1f + set.HpGrowthPerWave * waveIndex) * set.Waves[waveIndex].HpMultiplier;
        }

        public static float SpeedMultiplier(WaveSetDefinition set, int waveIndex)
        {
            return (1f + set.SpeedGrowthPerWave * waveIndex) * set.Waves[waveIndex].SpeedMultiplier;
        }

        private void StartNextWave(bool calledEarly, int bonusExp)
        {
            var index = WavesStarted;
            var wave = _set.Waves[index];
            WavesStarted++;
            CountdownRemaining = 0f;
            Phase = WavePhase.Spawning;

            var modifiers = new EnemyModifiers(HpMultiplier(_set, index), SpeedMultiplier(_set, index));
            _runners.Clear();
            foreach (var group in wave.Groups)
            {
                _runners.Add(new GroupRunner(group, _data.Enemies[group.Enemy], modifiers));
            }

            _bus.Publish(new WaveStarted { Number = WavesStarted, Total = TotalWaves, CalledEarly = calledEarly, BonusExp = bonusExp });
        }

        private void TickSpawning(float deltaTime)
        {
            var allDone = true;
            foreach (var runner in _runners)
            {
                runner.Timer -= deltaTime;
                while (runner.Remaining > 0 && runner.Timer <= 0f)
                {
                    _enemies.Spawn(runner.Definition, PickSpawn(runner.Group), runner.Modifiers);
                    runner.Remaining--;
                    runner.Timer += runner.Group.Interval;
                }

                if (runner.Remaining > 0)
                {
                    allDone = false;
                }
            }

            if (!allDone)
            {
                return;
            }

            var wasLast = WavesStarted >= TotalWaves;
            Phase = wasLast ? WavePhase.Finished : WavePhase.Countdown;
            CountdownRemaining = wasLast ? 0f : _set.TimeBetweenWaves;
            _bus.Publish(new WaveSpawningFinished { Number = WavesStarted, WasLast = wasLast });
        }

        private string PickSpawn(SpawnGroupDefinition group)
        {
            if (!string.IsNullOrEmpty(group.Spawn))
            {
                return group.Spawn;
            }

            var spawn = _spawns[_spawnRotation % _spawns.Count];
            _spawnRotation++;
            return spawn.Id;
        }

        private sealed class GroupRunner
        {
            public GroupRunner(SpawnGroupDefinition group, EnemyDefinition definition, EnemyModifiers modifiers)
            {
                Group = group;
                Definition = definition;
                Modifiers = modifiers;
                Remaining = group.Count;
                Timer = group.Delay;
            }

            public SpawnGroupDefinition Group { get; }

            public EnemyDefinition Definition { get; }

            public EnemyModifiers Modifiers { get; }

            public int Remaining { get; set; }

            /// <summary>Seconds until the next spawn of this group.</summary>
            public float Timer { get; set; }
        }
    }
}
