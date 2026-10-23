using UnityEngine;

namespace CQC.Game.Weapons
{
    public abstract class Weapon : MonoBehaviour
    {
        /// <summary>Muzzle speed in units per second, before the shooter's velocity is added; 0 when not a projectile weapon.</summary>
        public virtual float ProjectileSpeed => 0f;

        /// <summary>Seconds a shot lives; 0 when not a projectile weapon.</summary>
        public virtual float ProjectileLifetime => 0f;

        /// <summary>World direction shots leave in.</summary>
        public virtual Vector2 FireDirection => transform.right;

        public virtual void PrimaryFireStarted() { }

        public virtual void PrimaryFirePerformed() { }

        public virtual void PrimaryFireEnded() { }
    }
}
