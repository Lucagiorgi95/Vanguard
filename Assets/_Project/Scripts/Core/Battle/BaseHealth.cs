using System;
using Game.Core.Events;

namespace Game.Core.Battle
{
    /// <summary>The player's base. The battle is lost when its HP reaches 0.</summary>
    public sealed class BaseHealth
    {
        private readonly IEventBus _bus;

        public BaseHealth(int maxHp, IEventBus bus)
        {
            if (maxHp <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxHp), maxHp, "Base HP must be positive.");
            }

            Max = maxHp;
            Current = maxHp;
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        }

        public int Current { get; private set; }

        public int Max { get; }

        public bool IsDestroyed => Current <= 0;

        /// <summary>Broadcasts the current state (used when the battle starts so the HUD can draw it).</summary>
        public void PublishState()
        {
            _bus.Publish(new BaseHealthChanged { Current = Current, Max = Max, Delta = 0 });
        }

        /// <summary>Restores HP, never above the maximum (nothing once destroyed). Returns the HP actually restored.</summary>
        public int Heal(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Healing cannot be negative.");
            }

            var restored = IsDestroyed ? 0 : Math.Min(amount, Max - Current);
            if (restored > 0)
            {
                Current += restored;
                _bus.Publish(new BaseHealthChanged { Current = Current, Max = Max, Delta = restored });
            }

            return restored;
        }

        /// <summary>Applies damage, clamped at 0. Returns the HP actually lost.</summary>
        public int ApplyDamage(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "Damage cannot be negative.");
            }

            if (amount == 0 || IsDestroyed)
            {
                return 0;
            }

            var lost = Math.Min(amount, Current);
            Current -= lost;
            _bus.Publish(new BaseHealthChanged { Current = Current, Max = Max, Delta = -lost });
            if (IsDestroyed)
            {
                _bus.Publish(new BaseDestroyed());
            }

            return lost;
        }
    }
}
