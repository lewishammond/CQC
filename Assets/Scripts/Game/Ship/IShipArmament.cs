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

        /// <summary>Direct-hit damage of a primary shot landing <paramref name="flightSeconds"/> after firing, before the
        /// target's resistances (includes damage falloff over the shot's life).</summary>
        float PrimaryDamageAfter(float flightSeconds);

        /// <summary>Splash radius around a primary shot's impact, metres; 0 = direct contact only.</summary>
        float PrimaryAreaRadius { get; }

        /// <summary>Splash damage at the centre of a primary shot's impact; 0 without splash.</summary>
        float PrimaryAreaDamage { get; }

        /// <summary>Primary weapon charge, 1 = full. Always 1 for a weapon that needs no charge.</summary>
        float PrimaryEnergy01 { get; }

        /// <summary>Whether the primary weapon has enough charge for one more shot.</summary>
        bool PrimaryHasEnergyForShot { get; }

        /// <summary>Minimum seconds between primary shots.</summary>
        float PrimaryShotInterval { get; }

        /// <summary>Seconds until the primary weapon's shot spacing allows another shot; 0 = ready (charge permitting).</summary>
        float PrimarySecondsUntilReady { get; }

        /// <summary>Whether the primary weapon would fire a shot this instant if the trigger were held.</summary>
        bool PrimaryReady => PrimaryProjectileSpeed > 0f && PrimaryHasEnergyForShot && PrimarySecondsUntilReady <= 0f;
    }
}
