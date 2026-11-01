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

        /// <summary>World position shots start from.</summary>
        public virtual Vector2 MuzzlePosition => transform.position;

        /// <summary>Direct-hit damage of a shot fired now, at the start of its life (before the target's resistances).</summary>
        public virtual float Damage => 0f;

        /// <summary>Direct-hit damage of a shot that lands <paramref name="flightSeconds"/> after firing.</summary>
        public virtual float DamageAfter(float flightSeconds) => Damage;

        /// <summary>Splash radius around a shot's impact, metres; 0 = direct contact only.</summary>
        public virtual float AreaRadius => 0f;

        /// <summary>Splash damage at the centre of the impact; 0 without splash.</summary>
        public virtual float AreaDamage => 0f;

        /// <summary>Remaining charge, 1 = full. Always 1 for a weapon that needs no charge.</summary>
        public virtual float Charge01 => 1f;

        /// <summary>Whether there is enough charge for one more shot.</summary>
        public virtual bool HasChargeForShot => true;

        /// <summary>Minimum seconds between shots.</summary>
        public virtual float ShotInterval => 0f;

        /// <summary>Seconds until the shot spacing allows the next shot; 0 = it could fire now (charge permitting).</summary>
        public virtual float SecondsUntilReady => 0f;

        /// <summary>Back to a fresh state (full charge, ready to fire), e.g. when the ship respawns.</summary>
        public virtual void ResetState() { }

        /// <summary>Scales how fast charge comes back and what each shot costs (1 = as tuned), e.g. for a weapon-energy
        /// buff. Weapons without charge ignore it.</summary>
        public virtual void SetChargeModifiers(float rechargeMultiplier, float costMultiplier) { }

        /// <summary>A shot left the muzzle.</summary>
        public event System.Action Fired;

        /// <summary>The trigger is held and the weapon is ready, but there's no charge for a shot. Raised once per empty spell.</summary>
        public event System.Action DryFired;

        /// <summary>Charge went from "can't afford a shot" back to "can".</summary>
        public event System.Action Recharged;

        protected void RaiseFired() => Fired?.Invoke();
        protected void RaiseDryFired() => DryFired?.Invoke();
        protected void RaiseRecharged() => Recharged?.Invoke();

        public virtual void PrimaryFireStarted() { }

        public virtual void PrimaryFirePerformed() { }

        public virtual void PrimaryFireEnded() { }
    }
}
