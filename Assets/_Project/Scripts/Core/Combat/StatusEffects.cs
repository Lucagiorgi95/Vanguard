using System;

namespace Game.Core.Combat
{
    public enum StatusEffectType
    {
        /// <summary>Speed × (1 − magnitude).</summary>
        Slow = 0,

        /// <summary>Magnitude = Poison damage per second.</summary>
        Poison = 1,

        /// <summary>Magnitude = Fire damage per second.</summary>
        Burn = 2,

        /// <summary>Cannot move. Magnitude unused.</summary>
        Stun = 3,

        /// <summary>Armour reduced by magnitude (absolute, e.g. 0.2 = −20 points of armour).</summary>
        ArmorBreak = 4,
    }

    /// <summary>One effect as written in the data (on a tower level, a trap or an ability).</summary>
    public sealed class StatusEffectDefinition
    {
        public StatusEffectType Type { get; set; }

        public float Magnitude { get; set; }

        /// <summary>Seconds.</summary>
        public float Duration { get; set; }
    }

    /// <summary>
    /// Active effects on one enemy: one slot per type, no stacking.
    /// Re-applying an effect keeps the stronger magnitude and the longer remaining duration,
    /// so a weak slow never weakens a strong one and repeated hits simply keep it running.
    /// </summary>
    public sealed class StatusEffects
    {
        private const int TypeCount = 5;

        private readonly float[] _magnitude = new float[TypeCount];
        private readonly float[] _remaining = new float[TypeCount];

        public bool IsActive(StatusEffectType type)
        {
            return _remaining[(int)type] > 0f;
        }

        public float Magnitude(StatusEffectType type)
        {
            return IsActive(type) ? _magnitude[(int)type] : 0f;
        }

        public float Remaining(StatusEffectType type)
        {
            return Math.Max(0f, _remaining[(int)type]);
        }

        /// <summary>Movement multiplier: 0 when stunned, otherwise 1 − slow.</summary>
        public float SpeedMultiplier
        {
            get
            {
                if (IsActive(StatusEffectType.Stun))
                {
                    return 0f;
                }

                return 1f - Magnitude(StatusEffectType.Slow);
            }
        }

        public float ArmorBreak => Magnitude(StatusEffectType.ArmorBreak);

        public void Apply(StatusEffectType type, float magnitude, float duration)
        {
            if (duration <= 0f)
            {
                return;
            }

            var slot = (int)type;
            if (!IsActive(type))
            {
                _magnitude[slot] = magnitude;
                _remaining[slot] = duration;
                return;
            }

            _magnitude[slot] = Math.Max(_magnitude[slot], magnitude);
            _remaining[slot] = Math.Max(_remaining[slot], duration);
        }

        public void Apply(StatusEffectDefinition effect)
        {
            Apply(effect.Type, effect.Magnitude, effect.Duration);
        }

        /// <summary>
        /// Applies an effect to an enemy with crowd-control resistance <paramref name="controlResist"/> (0..1):
        /// slows are weaker and stuns shorter by that fraction. Damage over time and armour break are unchanged.
        /// </summary>
        public void Apply(StatusEffectDefinition effect, float controlResist)
        {
            var keep = 1f - Math.Max(0f, Math.Min(1f, controlResist));
            switch (effect.Type)
            {
                case StatusEffectType.Slow:
                    Apply(effect.Type, effect.Magnitude * keep, effect.Duration);
                    break;
                case StatusEffectType.Stun:
                    Apply(effect.Type, effect.Magnitude, effect.Duration * keep);
                    break;
                default:
                    Apply(effect);
                    break;
            }
        }

        /// <summary>
        /// Advances durations and returns the damage over time of this step: poison deals Poison damage,
        /// burn deals Fire damage, each only for the part of <paramref name="deltaTime"/> it was still active.
        /// </summary>
        public void Tick(float deltaTime, out float poisonDamage, out float burnDamage)
        {
            poisonDamage = DamageOverTime(StatusEffectType.Poison, deltaTime);
            burnDamage = DamageOverTime(StatusEffectType.Burn, deltaTime);

            for (var i = 0; i < TypeCount; i++)
            {
                if (_remaining[i] > 0f)
                {
                    _remaining[i] -= deltaTime;
                }
            }
        }

        public void Clear()
        {
            Array.Clear(_magnitude, 0, TypeCount);
            Array.Clear(_remaining, 0, TypeCount);
        }

        private float DamageOverTime(StatusEffectType effect, float deltaTime)
        {
            if (!IsActive(effect))
            {
                return 0f;
            }

            var activeTime = Math.Min(deltaTime, _remaining[(int)effect]);
            return _magnitude[(int)effect] * activeTime;
        }
    }
}
