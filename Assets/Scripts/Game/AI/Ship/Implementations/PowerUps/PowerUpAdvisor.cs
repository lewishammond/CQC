using CQC.Game.PowerUps;
using UnityEngine;

namespace CQC.Game.AI.Ship.PowerUps
{
    /// <summary>
    /// Pure rules for how much a bot wants a power-up and how far it will go for one. Kept modest on purpose: a bot
    /// detours only when the effect fixes a real problem, and low-skill bots barely look.
    /// </summary>
    public static class PowerUpAdvisor
    {
        /// <summary>Furthest a bot of <paramref name="skill"/> (0..1) will detour, in metres: 12 m at 0, 32 m at 1.</summary>
        public static float DetourRange(float skill) => Mathf.Lerp(12f, 32f, Mathf.Clamp01(skill));

        /// <summary>
        /// How useful <paramref name="role"/> is right now, 0..1. Health, shield and charge are fractions (1 = full);
        /// <paramref name="inFight"/> = an enemy is visible; <paramref name="travelling"/> = we have far to go.
        /// </summary>
        public static float Need(PowerUpRole role, float health01, float shield01, float charge01, bool inFight, bool travelling)
        {
            switch (role) {
                case PowerUpRole.Heal:
                    // Only when actually hurt; full health = no interest.
                    return Mathf.Clamp01((0.8f - health01) / 0.55f);
                case PowerUpRole.Defence:
                    return Mathf.Clamp01(Mathf.Max((0.6f - shield01) / 0.6f, inFight ? 0.3f : 0f));
                case PowerUpRole.Offence:
                    return inFight ? Mathf.Clamp01(0.5f + (0.6f - charge01)) : 0.15f;
                default:
                    return travelling ? 0.6f : 0.2f;
            }
        }

        /// <summary>
        /// Combined desire for a buoy <paramref name="distance"/> metres away, 0..1: need, falling with distance
        /// past the skill's detour range, and damped by skill so easy bots rarely bother.
        /// </summary>
        public static float Desire(float need, float distance, float skill)
        {
            float range = DetourRange(skill);
            if (distance >= range)
                return 0f;
            float near = 1f - distance / range;
            float interest = Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(skill));
            return Mathf.Clamp01(need * Mathf.Sqrt(near) * interest);
        }
    }
}
