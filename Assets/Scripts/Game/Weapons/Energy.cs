using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace CQC.Game.Weapons
{
    /// <summary>Tuning for a ship's energy pool: shots and dashes cost energy, which comes back after a quiet spell.</summary>
    [Serializable]
    public class EnergyData
    {
        [Tooltip("Energy when full. 0 = shots need no energy (and dashes are free).")]
        [FormerlySerializedAs("maxCharge")]
        [Min(0f)] public float maxEnergy = 100f;

        [Tooltip("Energy each shot costs.")]
        [Min(0f)] public float costPerShot = 4f;

        [Tooltip("Energy restored per second once recharging starts.")]
        [Min(0f)] public float rechargePerSecond = 40f;

        [Tooltip("Seconds after the last shot or dash before energy starts coming back.")]
        [Min(0f)] public float rechargeDelay = 0.5f;
    }

    /// <summary>Runtime energy pool (on the primary weapon; dashes spend it too), driven by a <see cref="EnergyData"/>.</summary>
    public sealed class Energy
    {
        private readonly EnergyData data;
        private float sinceLastSpend = float.PositiveInfinity;

        public Energy(EnergyData data)
        {
            this.data = data;
            Current = Max;
        }

        public float Current { get; private set; }

        /// <summary>Scales the recharge rate, e.g. for an energy buff. 1 = as tuned.</summary>
        public float RechargeMultiplier { get; set; } = 1f;

        /// <summary>Scales the charge each shot costs, e.g. for an energy buff. 1 = as tuned.</summary>
        public float CostMultiplier { get; set; } = 1f;

        /// <summary>Charge the next shot costs, after <see cref="CostMultiplier"/>.</summary>
        public float CostPerShot => data != null ? data.costPerShot * Mathf.Max(0f, CostMultiplier) : 0f;

        public float Max => data != null ? data.maxEnergy : 0f;

        /// <summary>1 = full. Always 1 for a weapon that needs no charge.</summary>
        public float Energy01 => Max > 0f ? Current / Max : 1f;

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

        /// <summary>Spends <paramref name="amount"/> (e.g. a dash). False, and nothing spent, when there isn't enough.</summary>
        public bool TrySpend(float amount)
        {
            if (Max <= 0f || amount <= 0f)
                return true;
            if (Current < amount)
                return false;
            Current -= amount;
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
