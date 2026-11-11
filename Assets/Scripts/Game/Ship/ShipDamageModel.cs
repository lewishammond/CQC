using CQC.Game.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Damage maths for <see cref="ShipDamageProfile"/>, shared by <see cref="ShipHealth"/> and the inspector so the
    /// numbers designers see are the numbers the game uses.
    /// </summary>
    internal static class ShipDamageModel
    {
        /// <summary>Raw damage (before resistance) from a wall or ram hit at <paramref name="speed"/>.</summary>
        public static float ImpactDamage(ShipDamageProfile profile, float speed, ImpactSource source)
        {
            float damage = Mathf.Max(0f, speed - profile.safeImpactSpeed) * profile.wallDamagePerSpeed;
            return source == ImpactSource.Ship ? damage * profile.ramDamageMultiplier : damage;
        }

        /// <summary>
        /// Share of wall damage a loose body of <paramref name="otherMass"/> deals to a ship of <paramref name="shipMass"/>:
        /// 1 for static walls (mass 0), ships and unknown masses; light rocks scale down to the profile's floor.
        /// </summary>
        public static float MassMultiplier(ShipDamageProfile profile, ImpactSource source, float otherMass, float shipMass)
        {
            if (source != ImpactSource.Wall || otherMass <= 0f || shipMass <= 0f)
                return 1f;
            float t = Mathf.Clamp01(otherMass / shipMass / profile.fullDamageMassRatio);
            return Mathf.Lerp(profile.minRockDamageMultiplier, 1f, t);
        }

        /// <summary>Raw damage from a wall, rock or ram hit, scaled down for light loose rocks.</summary>
        public static float ImpactDamage(ShipDamageProfile profile, in ImpactInfo impact) =>
            ImpactDamage(profile, impact.Speed, impact.Source) *
            MassMultiplier(profile, impact.Source, impact.OtherMass, impact.ReceiverMass);

        /// <summary>Whether one hit of this raw damage explodes the ship outright.</summary>
        public static bool IsCritical(ShipDamageProfile profile, float rawDamage) =>
            profile.criticalWallDamage > 0f && rawDamage >= profile.criticalWallDamage;

        /// <summary>Raw damage from a weapon hit after the profile's per-source multiplier.</summary>
        public static float WeaponDamage(ShipDamageProfile profile, float rawDamage, ImpactSource source) => source switch
        {
            ImpactSource.Bullet => rawDamage * profile.bulletDamageMultiplier,
            ImpactSource.Explosion => rawDamage * profile.explosionDamageMultiplier,
            _ => rawDamage
        };

        /// <summary>Whether shields soak hits from <paramref name="source"/>: weapons do, walls and rams go straight to the hull.</summary>
        public static bool HitsShield(ImpactSource source) => IsWeapon(source);

        /// <summary>Bullets and explosions, which carry their own damage and ignore the crash grace window.</summary>
        public static bool IsWeapon(ImpactSource source) => source is ImpactSource.Bullet or ImpactSource.Explosion;

        /// <summary>Seconds a dented shield takes to refill from empty-but-online, after its delay; infinity without recharge.</summary>
        public static float ShieldRefillTime(ShipDamageProfile profile) =>
            profile.shieldRechargePerSecond > 0f ? profile.shieldRechargeDelay + profile.shieldCapacity / profile.shieldRechargePerSecond
                : float.PositiveInfinity;

        /// <summary>Damage actually taken after resistance.</summary>
        public static float Resist(ShipDamageProfile profile, float rawDamage) => rawDamage * (1f - profile.damageResistance);

        /// <summary>Raw damage the ship can absorb from full health.</summary>
        public static float EffectiveHealth(ShipDamageProfile profile) => profile.startingHealth / (1f - profile.damageResistance);

        /// <summary>Impact speed that deals <paramref name="rawDamage"/>, or infinity if walls deal no damage.</summary>
        public static float SpeedForDamage(ShipDamageProfile profile, float rawDamage, ImpactSource source = ImpactSource.Wall)
        {
            float perSpeed = profile.wallDamagePerSpeed * (source == ImpactSource.Ship ? profile.ramDamageMultiplier : 1f);
            return perSpeed > 0f ? profile.safeImpactSpeed + rawDamage / perSpeed : float.PositiveInfinity;
        }

        /// <summary>Seconds from the last hit until health is full again, or infinity without regeneration.</summary>
        public static float TimeToFullRegen(ShipDamageProfile profile, float fromHealth)
        {
            float missing = Mathf.Max(0f, profile.startingHealth - fromHealth);
            if (missing <= 0f)
                return 0f;
            return profile.regenPerSecond > 0f ? profile.regenDelay + missing / profile.regenPerSecond : float.PositiveInfinity;
        }
    }
}
