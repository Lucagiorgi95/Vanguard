using System;
using Game.Core.Battle;
using Game.Core.Data;
using Game.Core.Events;

namespace Game.Core.Progression
{
    public struct ExperienceChanged : IGameEvent
    {
        public int Level;

        /// <summary>EXP gathered towards the next level.</summary>
        public int ExpIntoLevel;

        /// <summary>EXP the current level needs in total.</summary>
        public int ExpForNextLevel;

        public int Gained;
    }

    public struct LeveledUp : IGameEvent
    {
        public int Level;
    }

    /// <summary>
    /// Battle level. EXP comes from killed enemies and from calling waves early.
    /// Level L → L+1 costs firstLevelExp + expIncreasePerLevel × (L − 1); leftover EXP carries over,
    /// so a big gain can grant several levels at once (one LeveledUp each).
    /// </summary>
    public sealed class ExperienceService : IDisposable
    {
        private readonly ExperienceConfig _config;
        private readonly IEventBus _bus;
        private readonly IDisposable[] _subscriptions;

        public ExperienceService(ExperienceConfig config, IEventBus bus)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _subscriptions = new[]
            {
                bus.Subscribe<EnemyKilled>(e => Add(e.Exp)),
                bus.Subscribe<WaveStarted>(e => Add(e.BonusExp)),
            };
        }

        public int Level { get; private set; } = 1;

        public int ExpIntoLevel { get; private set; }

        public int TotalExp { get; private set; }

        public int ExpForNextLevel => ExpNeeded(Level);

        public int ExpNeeded(int level)
        {
            return _config.FirstLevelExp + _config.ExpIncreasePerLevel * (level - 1);
        }

        public void Add(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            TotalExp += amount;
            ExpIntoLevel += amount;
            var levelsGained = 0;
            while (ExpIntoLevel >= ExpForNextLevel)
            {
                ExpIntoLevel -= ExpForNextLevel;
                Level++;
                levelsGained++;
            }

            PublishState(amount);
            for (var i = levelsGained - 1; i >= 0; i--)
            {
                _bus.Publish(new LeveledUp { Level = Level - i });
            }
        }

        public void PublishState(int gained = 0)
        {
            _bus.Publish(new ExperienceChanged
            {
                Level = Level,
                ExpIntoLevel = ExpIntoLevel,
                ExpForNextLevel = ExpForNextLevel,
                Gained = gained,
            });
        }

        public void Dispose()
        {
            foreach (var subscription in _subscriptions)
            {
                subscription.Dispose();
            }
        }
    }
}
