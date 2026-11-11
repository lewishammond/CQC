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

        /// <summary>Remaining energy, 1 = full. Always 1 for a weapon that needs no energy.</summary>
        public virtual float Energy01 => 1f;

        /// <summary>Whether there is enough energy for one more shot.</summary>
        public virtual bool HasEnergyForShot => true;

        /// <summary>Minimum seconds between shots.</summary>
        public virtual float ShotInterval => 0f;

        /// <summary>Seconds until the shot spacing allows the next shot; 0 = it could fire now (energy permitting).</summary>
        public virtual float SecondsUntilReady => 0f;

        /// <summary>Back to a fresh state (full energy, ready to fire), e.g. when the ship respawns.</summary>
        public virtual void ResetState() { }

        /// <summary>Scales how fast energy comes back and what each shot costs (1 = as tuned), e.g. for an energy
        /// buff. Weapons without energy ignore it.</summary>
        public virtual void SetEnergyModifiers(float rechargeMultiplier, float costMultiplier) { }

        /// <summary>
        /// Spends <paramref name="amount"/> from the energy pool for something other than a shot (a dash). False, and
        /// nothing spent, when there isn't enough. Weapons without energy always allow it.
        /// </summary>
        public virtual bool TrySpendEnergy(float amount) => true;

        /// <summary>Whether the pool holds at least <paramref name="amount"/>.</summary>
        public virtual bool HasEnergy(float amount) => true;

        /// <summary>A shot left the muzzle.</summary>
        public event System.Action Fired;

        /// <summary>The trigger is held and the weapon is ready, but there's no energy for a shot. Raised once per empty spell.</summary>
        public event System.Action DryFired;

        /// <summary>Energy went from "can't afford a shot" back to "can".</summary>
        public event System.Action Recharged;

        protected void RaiseFired() => Fired?.Invoke();
        protected void RaiseDryFired() => DryFired?.Invoke();
        protected void RaiseRecharged() => Recharged?.Invoke();

        public virtual void PrimaryFireStarted() { }

        public virtual void PrimaryFirePerformed() { }

        public virtual void PrimaryFireEnded() { }
    }
}
