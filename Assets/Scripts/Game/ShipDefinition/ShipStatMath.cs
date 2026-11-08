using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
    /// <summary>
    /// Pure formulas that turn raw tuning numbers into comparable "how good is this" metrics,
    /// and rank those metrics across ships into 0-10 display ratings.
    /// </summary>
    public static class ShipStatMath
    {
        public const int MinRating = 2;
        public const int MidRating = 6;

        /// <summary>Top speed, with a bonus for reaching it quickly.</summary>
        public static float Speed(float topSpeed, float accelTime) =>
            topSpeed * (0.75f + 0.25f * Mathf.Clamp01(1f / Mathf.Max(0.01f, accelTime)));

        /// <summary>Turn rate scaled by how snappily the ship settles onto a heading.</summary>
        public static float Agility(float maxTurnRate, float turnSettleTime) =>
            maxTurnRate / Mathf.Sqrt(Mathf.Max(0.01f, turnSettleTime));

        /// <summary>
        /// Shots per second the weapon can keep up forever. Charge never refills while firing, so a held trigger
        /// cycles: empty the pool, wait out the recharge delay, refill to full, repeat.
        /// </summary>
        public static float SustainedShotsPerSecond(float bulletsPerSecond, float maxCharge, float costPerShot,
            float rechargePerSecond, float rechargeDelay)
        {
            if (maxCharge <= 0f || costPerShot <= 0f)
                return bulletsPerSecond;
            if (rechargePerSecond <= 0f)
                return 0f;
            var shots = ShotsFromFull(maxCharge, costPerShot);
            var cycle = shots / Mathf.Max(0.01f, bulletsPerSecond) + rechargeDelay + maxCharge / rechargePerSecond;
            return shots / cycle;
        }

        /// <summary>
        /// Damage per second over a long fight: a full-energy opening burst plus sustained fire, averaged over
        /// <paramref name="window"/> seconds.
        /// </summary>
        public static float Dps(float damagePerShot, float bulletsPerSecond, float maxCharge, float costPerShot,
            float rechargePerSecond, float rechargeDelay, float window = 10f)
        {
            if (maxCharge <= 0f || costPerShot <= 0f)
                return damagePerShot * bulletsPerSecond;
            var burstShots = Mathf.Min(ShotsFromFull(maxCharge, costPerShot), bulletsPerSecond * window);
            var burstSeconds = burstShots / Mathf.Max(0.01f, bulletsPerSecond);
            var sustained = SustainedShotsPerSecond(bulletsPerSecond, maxCharge, costPerShot, rechargePerSecond, rechargeDelay);
            var shots = burstShots + Mathf.Max(0f, window - burstSeconds) * sustained;
            return damagePerShot * shots / window;
        }

        /// <summary>Hull damage the ship can absorb after resistance.</summary>
        public static float EffectiveHp(float startingHealth, float damageResistance) =>
            startingHealth / Mathf.Max(0.1f, 1f - damageResistance);

        /// <summary>Shield value: capacity, plus what it gives back over a 10 s fight once recharging.</summary>
        public static float Shield(float capacity, float rechargeDelay, float rechargePerSecond, float window = 10f) =>
            capacity <= 0f ? 0f : capacity + Mathf.Max(0f, window - rechargeDelay) * rechargePerSecond * 0.5f;

        /// <summary>
        /// Weapon energy: shots from a full pool (charge never refills while firing), plus how fast the pool comes back.
        /// Weapons that need no charge get a large fixed score.
        /// </summary>
        public static float Energy(float bulletsPerSecond, float maxCharge, float costPerShot, float rechargePerSecond, float rechargeDelay)
        {
            if (maxCharge <= 0f || costPerShot <= 0f)
                return 100f;
            var shotsFromFull = Mathf.Min(ShotsFromFull(maxCharge, costPerShot), 100f);
            var refillSeconds = rechargeDelay + (rechargePerSecond > 0f ? maxCharge / rechargePerSecond : 30f);
            return shotsFromFull + 10f / Mathf.Max(0.1f, refillSeconds);
        }

        /// <summary>Shots fired from a full pool before it runs dry.</summary>
        private static float ShotsFromFull(float maxCharge, float costPerShot) => Mathf.Floor(maxCharge / costPerShot);

        /// <summary>Linear rank: lowest metric -> <see cref="MinRating"/>, highest -> 10. All equal -> <see cref="MidRating"/>.</summary>
        public static void Normalise(IReadOnlyList<float> metrics, IList<int> ratings)
        {
            var min = float.PositiveInfinity;
            var max = float.NegativeInfinity;
            for (var i = 0; i < metrics.Count; i++) {
                min = Mathf.Min(min, metrics[i]);
                max = Mathf.Max(max, metrics[i]);
            }

            for (var i = 0; i < metrics.Count; i++) {
                if (max - min <= Mathf.Epsilon * Mathf.Max(1f, Mathf.Abs(max))) {
                    ratings[i] = MidRating;
                    continue;
                }
                var t = (metrics[i] - min) / (max - min);
                ratings[i] = Mathf.RoundToInt(Mathf.Lerp(MinRating, ShipDisplayStats.MaxValue, t));
            }
        }
    }
}
