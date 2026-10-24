using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>What a ship's guns do, read-only; for lead prediction and range checks.</summary>
    public interface IShipArmament
    {
        /// <summary>Primary weapon muzzle speed, units per second, before the shooter's own velocity is added. 0 = none.</summary>
        float PrimaryProjectileSpeed { get; }

        /// <summary>How long a primary shot lives, seconds. 0 = none.</summary>
        float PrimaryProjectileLifetime { get; }

        /// <summary>World direction primary shots leave the ship (the barrel, not necessarily the nose).</summary>
        Vector2 PrimaryFireDirection { get; }

        /// <summary>World position primary shots start from (the muzzle, not necessarily the ship's centre).</summary>
        Vector2 PrimaryMuzzlePosition { get; }

        /// <summary>How far a primary shot travels relative to the shooter before it expires, metres. 0 = none.</summary>
        float PrimaryRange => PrimaryProjectileSpeed * PrimaryProjectileLifetime;
    }
}
