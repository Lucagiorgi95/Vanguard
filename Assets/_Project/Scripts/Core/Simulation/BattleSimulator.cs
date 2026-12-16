using System;
using System.Collections.Generic;
using Game.Core.Battle;
using Game.Core.Collection;
using Game.Core.Data;
using Game.Core.Events;
using Game.Core.Randomness;

namespace Game.Core.Simulation
{
    /// <summary>Outcome of one simulated battle.</summary>
    public sealed class SimulationResult
    {
        public string MapId { get; set; }

        public int Seed { get; set; }

        public BattleOutcome? Outcome { get; set; }

        public int BaseHp { get; set; }

        public int BaseMaxHp { get; set; }

        public int Stars { get; set; }

        /// <summary>Battle seconds simulated.</summary>
        public float Duration { get; set; }

        /// <summary>Battle level reached.</summary>
        public int Level { get; set; }

        public int Towers { get; set; }

        /// <summary>Waves started when the battle ended (where a defeat happened).</summary>
        public int Wave { get; set; }

        public bool Victory => Outcome == BattleOutcome.Victory;

        public override string ToString()
        {
            return $"{MapId} seed {Seed}: {(Outcome.HasValue ? Outcome.ToString() : "Timeout")}, base {BaseHp}/{BaseMaxHp}, "
                   + $"{Stars} stars, level {Level}, {Towers} towers, wave {Wave}, {Duration:0}s";
        }
    }

    /// <summary>
    /// Plays whole battles without Unity, with <see cref="BattleBot"/> as the player, at a fixed time step.
    /// Used by balance tests and by the balance report in the Editor.
    /// </summary>
    public static class BattleSimulator
    {
        public const float TimeStep = 1f / 30f;

        /// <summary>A battle that lasts longer than this (battle seconds) is stopped and reported as a timeout.</summary>
        public const float MaxDuration = 3600f;

        public static SimulationResult Run(GameData data, string mapId, IReadOnlyList<CardDefinition> deck, CardLevels levels, int seed)
        {
            if (!data.Maps.TryGetValue(mapId, out var map))
            {
                throw new ArgumentException($"Unknown map '{mapId}'.", nameof(mapId));
            }

            var bus = new EventBus(e => throw e);
            using (var session = new BattleSession(data, map, bus, new SeededRandom(seed), deck, levels))
            {
                var bot = new BattleBot(session);
                session.Start();
                while (!session.IsOver && session.ElapsedTime < MaxDuration)
                {
                    bot.Act();
                    if (session.IsWaitingForPlayer)
                    {
                        // The bot could not resolve the pending card: drop the run rather than loop forever.
                        break;
                    }

                    session.Tick(TimeStep);
                }

                var result = new SimulationResult
                {
                    MapId = mapId,
                    Seed = seed,
                    Outcome = session.IsOver ? session.Outcome : (BattleOutcome?)null,
                    BaseHp = session.Base.Current,
                    BaseMaxHp = session.Base.Max,
                    Duration = session.ElapsedTime,
                    Level = session.Experience.Level,
                    Towers = session.Build.Towers.Count,
                    Wave = session.Waves.WavesStarted,
                };
                result.Stars = RewardCalculator.StarsFor(result.Victory, result.BaseHp, result.BaseMaxHp, data.Config.Rewards);
                return result;
            }
        }
    }
}
