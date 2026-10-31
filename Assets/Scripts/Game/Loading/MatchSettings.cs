using System;

namespace CQC.Game.Loading
{
    /// <summary>Ship health as a share of each ship's normal health.</summary>
    public enum ShipHealthScale
    {
        Half = 50,
        Normal = 100,
        Double = 200
    }

    /// <summary>Rules chosen on the Match Settings screen that apply to every ship in the match.</summary>
    [Serializable]
    public sealed class MatchSettings
    {
        /// <summary>Whether ships start with flight assist on. Pilots can still toggle it during the match.</summary>
        public bool FlightAssist = true;
        /// <summary>Ship health relative to normal. Not applied yet: ships have no health system.</summary>
        public ShipHealthScale ShipHealth = ShipHealthScale.Normal;
        /// <summary>Whether ramming and hull impacts deal damage. Not applied yet: there is no damage system.</summary>
        public bool CollisionDamage = true;
        /// <summary>Whether teammates' weapons can damage each other in team modes. Rams and walls always hurt.</summary>
        public bool FriendlyFire;

        /// <summary><see cref="ShipHealth"/> as a multiplier, e.g. 0.5 for Half.</summary>
        public float ShipHealthMultiplier => (int)ShipHealth / 100f;

        public MatchSettings Clone() => (MatchSettings)MemberwiseClone();
    }
}
