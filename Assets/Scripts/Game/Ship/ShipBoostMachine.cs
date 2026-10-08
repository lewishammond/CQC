using UnityEngine;

namespace CQC.Game.Ship
{
    internal struct ShipBoostTuning
    {
        public float EnergyMax;
        public float RegenPerSecond;
        public float RegenDelay;
        public float DrainPerSecond;
        public float HoldDelay;
        public float BoostMultiplier;
        public float DashCost;
        public float DashDuration;
        public float DashCooldown;
    }

    internal enum ShipBoostPhase
    {
        Idle,
        Dashing,
        Boosting
    }

    internal struct ShipBoostEvents
    {
        public bool DashStarted;
        public bool BoostStarted;
        public bool BoostEnded;
    }

    /// <summary>
    /// One button, two moves: pressing dashes instantly (no tap latency); keeping it held
    /// past <see cref="ShipBoostTuning.HoldDelay"/> rolls into a sustained boost that drains energy.
    /// Pure value type so the runtime, the offline simulator and tests share it.
    /// </summary>
    internal struct ShipBoostMachine
    {
        public float Energy;
        public ShipBoostPhase Phase;
        public Vector2 DashDirection;

        private bool m_WasHeld;
        private float m_HeldTime;
        private float m_DashTimeLeft;
        private float m_CooldownLeft;
        private float m_RegenDelayLeft;
        private bool m_BoostLocked;

        public static ShipBoostMachine Create(in ShipBoostTuning tuning) => new() { Energy = tuning.EnergyMax };

        public readonly bool IsDashing => Phase == ShipBoostPhase.Dashing;
        public readonly bool IsBoosting => Phase == ShipBoostPhase.Boosting;
        public readonly float SpeedMultiplier(in ShipBoostTuning tuning) => IsBoosting ? tuning.BoostMultiplier : 1f;
        public readonly float Energy01(in ShipBoostTuning tuning) => tuning.EnergyMax > 0f ? Energy / tuning.EnergyMax : 0f;

        /// <param name="dashDirection">Direction a dash would take this step (move input, else the nose).</param>
        public ShipBoostEvents Step(bool held, Vector2 dashDirection, in ShipBoostTuning tuning, float deltaTime)
        {
            var events = new ShipBoostEvents();
            bool pressed = held && !m_WasHeld;
            m_WasHeld = held;
            m_HeldTime = held ? m_HeldTime + deltaTime : 0f;
            // Running dry locks boost until the button is released, so a held button doesn't flicker on as energy trickles back.
            if (!held)
                m_BoostLocked = false;
            m_CooldownLeft = Mathf.Max(0f, m_CooldownLeft - deltaTime);
            Energy = Mathf.Min(Energy, tuning.EnergyMax);

            if (Phase == ShipBoostPhase.Dashing)
            {
                m_DashTimeLeft -= deltaTime;
                if (m_DashTimeLeft <= 0f)
                {
                    Phase = ShipBoostPhase.Idle;
                    m_CooldownLeft = tuning.DashCooldown;
                }
            }

            if (pressed && Phase != ShipBoostPhase.Dashing && m_CooldownLeft <= 0f && Energy >= tuning.DashCost)
            {
                if (Phase == ShipBoostPhase.Boosting)
                    events.BoostEnded = true;

                Phase = ShipBoostPhase.Dashing;
                DashDirection = dashDirection.sqrMagnitude > 0.0001f ? dashDirection.normalized : Vector2.up;
                Energy -= tuning.DashCost;
                m_DashTimeLeft = tuning.DashDuration;
                m_RegenDelayLeft = tuning.RegenDelay;
                events.DashStarted = true;
            }

            if (Phase == ShipBoostPhase.Idle && held && !m_BoostLocked && m_HeldTime >= tuning.HoldDelay && Energy > 0f && tuning.DrainPerSecond > 0f)
            {
                Phase = ShipBoostPhase.Boosting;
                events.BoostStarted = true;
            }

            if (Phase == ShipBoostPhase.Boosting)
            {
                Energy -= tuning.DrainPerSecond * deltaTime;
                m_RegenDelayLeft = tuning.RegenDelay;
                if (!held || Energy <= 0f)
                {
                    m_BoostLocked = Energy <= 0f;
                    Energy = Mathf.Max(0f, Energy);
                    Phase = ShipBoostPhase.Idle;
                    events.BoostEnded = true;
                }
            }
            else if (Phase == ShipBoostPhase.Idle)
            {
                if (m_RegenDelayLeft > 0f)
                    m_RegenDelayLeft -= deltaTime;
                else
                    Energy = Mathf.Min(tuning.EnergyMax, Energy + tuning.RegenPerSecond * deltaTime);
            }

            return events;
        }
    }
}
