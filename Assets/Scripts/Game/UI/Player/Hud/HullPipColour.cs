using UnityEngine;

namespace CQC.Game.UI.Player.Hud
{
    /// <summary>
    /// The lit colour of hull pips: the hull colour, stepping to the critical colour below the critical threshold, faster
    /// as the hull runs out. Shared by the HUD hull row and the over-ship hull bars so both pulse the same way.
    /// </summary>
    public static class HullPipColour
    {
        public static Color Lit(PlayerHudJuice juice, float health01)
        {
            if (health01 > juice.criticalThreshold || health01 <= 0f)
                return juice.hull.lit;

            float criticality = Mathf.InverseLerp(juice.criticalThreshold, 0f, health01);
            float rate = Mathf.Lerp(juice.criticalMinRate, juice.criticalMaxRate, criticality);
            bool pulseOn = Mathf.FloorToInt(Time.unscaledTime * rate * 2f) % 2 == 1;
            return pulseOn ? juice.criticalPulseColor : juice.hull.lit;
        }
    }
}
