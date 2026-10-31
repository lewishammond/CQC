using UnityEngine;

namespace CQC.Game.UI.Player.Hud
{
    /// <summary>Which row of the HUD pip rail.</summary>
    public enum HudRow
    {
        Shield,
        Hull,
        Charge,
    }

    /// <summary>A HUD row that can flash in a tint to show something is acting on it, such as a power-up.</summary>
    public interface IPipRowPulse
    {
        HudRow Row { get; }

        /// <summary>Sweeps a flash in <paramref name="tint"/> along the row and settles it.</summary>
        void Pulse(Color tint);

        /// <summary>While <paramref name="on"/>, the row's lit pips breathe in <paramref name="tint"/> so the boost stays visible.</summary>
        void SetBoost(bool on, Color tint);
    }

    /// <summary>Shared look for a boosted row: the lit colour breathes toward the effect's tint.</summary>
    public static class PipRowBoost
    {
        public static Color Apply(Color lit, bool on, Color tint, PlayerHudJuice juice)
        {
            if (!on)
                return lit;
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f * juice.powerUpBoostRate);
            Color colour = Color.Lerp(lit, tint, Mathf.Lerp(juice.powerUpBoostMin, 1f, wave));
            // Brightness breathes too, so a boost in the row's own colour (shield blue on shield) still reads.
            float gain = Mathf.Pow(2f, juice.powerUpBoostGlowStops * wave);
            return new Color(colour.r * gain, colour.g * gain, colour.b * gain, lit.a);
        }
    }
}
