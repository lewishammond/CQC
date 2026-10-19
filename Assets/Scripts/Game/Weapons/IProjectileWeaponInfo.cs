using UnityEngine;

namespace CQC.Game.Weapons
{
    /// <summary>Ballistics of a projectile weapon, for aiming with lead (AI) or showing range (UI).</summary>
    public interface IProjectileWeaponInfo
    {
        /// <summary>Muzzle speed in world units per second, before the owner's velocity is added.</summary>
        float ProjectileSpeed { get; }
        /// <summary>Seconds a projectile flies before it expires.</summary>
        float ProjectileLifetime { get; }
        float ShotsPerSecond { get; }
        /// <summary>Where projectiles leave from; they travel along its right (+X) axis.</summary>
        Transform Muzzle { get; }
        /// <summary>Whether projectiles add the owner's velocity to their own.</summary>
        bool InheritsOwnerVelocity { get; }
    }
}
