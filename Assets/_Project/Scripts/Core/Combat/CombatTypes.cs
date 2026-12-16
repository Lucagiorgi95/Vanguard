namespace Game.Core.Combat
{
    /// <summary>
    /// Damage type. Physical damage is reduced by armour; every elemental type by magic resistance.
    /// The same names are the synergy tags of towers and upgrades (Fisico, Fuoco, Ghiaccio, Elettrico, Veleno).
    /// </summary>
    public enum DamageType
    {
        Physical = 0,
        Fire = 1,
        Ice = 2,
        Electric = 3,
        Poison = 4,
    }

    /// <summary>Which enemy a tower shoots at among those in range.</summary>
    public enum TargetPriority
    {
        /// <summary>Closest to the base (least distance left).</summary>
        First = 0,

        /// <summary>Furthest from the base.</summary>
        Last = 1,

        /// <summary>Most current HP.</summary>
        Strongest = 2,

        /// <summary>Nearest to the tower.</summary>
        Closest = 3,
    }

    /// <summary>Which enemies a tower can hit.</summary>
    public enum TargetLayer
    {
        Ground = 0,
        Air = 1,
        Both = 2,
    }

    /// <summary>Damage mitigation, shared by projectiles and damage over time.</summary>
    public static class DamageCalculator
    {
        /// <summary>
        /// Physical: raw × (1 − effective armour), with effective armour = clamp(armour − armourBreak, 0, maxArmor).
        /// Elemental: raw × (1 − clamp(magicResist, 0, maxArmor)).
        /// </summary>
        public static float Mitigate(float raw, DamageType type, float armor, float armorBreak, float magicResist, float maxArmor)
        {
            if (raw <= 0f)
            {
                return 0f;
            }

            var reduction = type == DamageType.Physical
                ? Clamp(armor - armorBreak, 0f, maxArmor)
                : Clamp(magicResist, 0f, maxArmor);
            return raw * (1f - reduction);
        }

        private static float Clamp(float value, float min, float max)
        {
            return value < min ? min : value > max ? max : value;
        }
    }
}
