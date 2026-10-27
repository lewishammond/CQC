using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// A ship's shield charge, driven by <see cref="ShipHealth"/>. While online it soaks weapon damage; a dented shield
    /// refills after a quiet spell. Once it breaks it goes offline and recharges in the background over the profile's
    /// reboot time, whatever happens, then comes back online at full charge. Plain C# so it can be tested without a scene.
    /// </summary>
    public sealed class ShipShield
    {
        private readonly ShipDamageProfile m_Profile;
        private float m_LastHitTime = float.NegativeInfinity;

        public ShipShield(ShipDamageProfile profile)
        {
            m_Profile = profile;
            Reset();
        }

        public float Charge { get; private set; }
        public float Max => m_Profile != null ? m_Profile.shieldCapacity : 0f;
        public float Charge01 => Max > 0f ? Charge / Max : 0f;

        /// <summary>Soaking damage. False with no shields, and while broken and recharging.</summary>
        public bool IsOnline { get; private set; }

        /// <summary>Broken and recharging in the background; comes back online when full.</summary>
        public bool IsRebooting => !IsOnline && Max > 0f;

        /// <summary>Full and online, as after a respawn. No events: nothing broke or came back.</summary>
        public void Reset()
        {
            Charge = Max;
            IsOnline = Max > 0f;
            m_LastHitTime = float.NegativeInfinity;
        }

        /// <summary>Takes as much of <paramref name="damage"/> as the charge allows and returns it; the rest is the hull's.
        /// Nothing is absorbed while offline.</summary>
        public float Absorb(float damage, float now, out bool broke)
        {
            broke = false;
            if (!IsOnline || damage <= 0f)
                return 0f;

            float absorbed = damage < Charge ? damage : Charge;
            Charge -= absorbed;
            m_LastHitTime = now;
            if (Charge <= 0f)
            {
                Charge = 0f;
                IsOnline = false;
                broke = true;
            }

            return absorbed;
        }

        /// <summary>Recharges by <paramref name="deltaTime"/>. True on the tick the shield comes back online.</summary>
        public bool Tick(float deltaTime, float now)
        {
            float max = Max;
            if (max <= 0f || Charge >= max)
                return false;

            if (IsOnline)
            {
                if (now - m_LastHitTime >= m_Profile.shieldRechargeDelay)
                    Charge = Mathf.Min(max, Charge + m_Profile.shieldRechargePerSecond * deltaTime);
                return false;
            }

            Charge = Mathf.Min(max, Charge + max / m_Profile.shieldRebootTime * deltaTime);
            if (Charge < max)
                return false;
            IsOnline = true;
            return true;
        }
    }
}
