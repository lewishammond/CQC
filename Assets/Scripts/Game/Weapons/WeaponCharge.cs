using System;
using UnityEngine;

namespace CQC.Game.Weapons
{
    /// <summary>Tuning for a weapon's energy pool: every shot costs charge, which comes back after a quiet spell.</summary>
    [Serializable]
    public class WeaponChargeData
    {
        [Tooltip("Charge when full. 0 = the weapon needs no charge.")]
        [Min(0f)] public float maxCharge = 100f;

        [Tooltip("Charge each shot costs.")]
        [Min(0f)] public float costPerShot = 4f;

        [Tooltip("Charge restored per second once recharging starts.")]
        [Min(0f)] public float rechargePerSecond = 40f;

        [Tooltip("Seconds after the last shot before charge starts coming back.")]
        [Min(0f)] public float rechargeDelay = 0.5f;
    }

    /// <summary>Runtime energy pool for one weapon, driven by a <see cref="WeaponChargeData"/>.</summary>
    public sealed class WeaponCharge
    {
        private readonly WeaponChargeData data;
        private float sinceLastSpend = float.PositiveInfinity;

        public WeaponCharge(WeaponChargeData data)
        {
            this.data = data;
            Current = Max;
        }

        public float Current { get; private set; }

        /// <summary>Scales the recharge rate, e.g. for a weapon-energy buff. 1 = as tuned.</summary>
        public float RechargeMultiplier { get; set; } = 1f;

        /// <summary>Scales the charge each shot costs, e.g. for a weapon-energy buff. 1 = as tuned.</summary>
        public float CostMultiplier { get; set; } = 1f;

        /// <summary>Charge the next shot costs, after <see cref="CostMultiplier"/>.</summary>
        public float CostPerShot => data != null ? data.costPerShot * Mathf.Max(0f, CostMultiplier) : 0f;

        public float Max => data != null ? data.maxCharge : 0f;

        /// <summary>1 = full. Always 1 for a weapon that needs no charge.</summary>
        public float Charge01 => Max > 0f ? Current / Max : 1f;

        /// <summary>Whether there is enough charge for one more shot.</summary>
        public bool CanAfford => Max <= 0f || Current >= CostPerShot;

        /// <summary>Pays for one shot. False, and nothing spent, when there isn't enough charge.</summary>
        public bool TrySpend()
        {
            if (!CanAfford)
                return false;
            if (Max > 0f)
                Current = Mathf.Max(0f, Current - CostPerShot);
            sinceLastSpend = 0f;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (Max <= 0f)
                return;

            sinceLastSpend += deltaTime;
            if (sinceLastSpend < data.rechargeDelay || Current >= Max)
                return;

            Current = Mathf.Min(Max, Current + data.rechargePerSecond * Mathf.Max(0f, RechargeMultiplier) * deltaTime);
        }

        public void Refill()
        {
            Current = Max;
            sinceLastSpend = float.PositiveInfinity;
        }
    }
}
