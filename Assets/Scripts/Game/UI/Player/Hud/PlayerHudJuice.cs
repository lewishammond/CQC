using System;
using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.UI.Player.Hud
{
    /// <summary>
    /// Every size, colour, timing and strength of the player HUD pip rail: a row of shield pips over the hull pips, with a
    /// slim weapon-charge row under them, on a dark plate. Lost pips flash white, pop and throw square sparks; regained pips
    /// flash in; the hull pulses Red / Wine when critical; a restored shield and a full weapon sweep a white flash along the
    /// row. Rows tick in left to right on spawn.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerHudJuice", menuName = "CQC/UI/Juice/Player HUD", order = -895)]
    public sealed class PlayerHudJuice : ScriptableObject
    {
        /// <summary>One row of pips: its look and which changes get juice.</summary>
        [Serializable]
        public struct Row
        {
            [Tooltip("Pip shape. Empty draws a plain rectangle.")]
            public Sprite sprite;
            [Min(1)] public int count;
            [Tooltip("Size of one pip in reference pixels (1080p).")]
            public Vector2 pipSize;
            [Tooltip("Distance from one pip to the next; the gap between pips is this minus the width.")]
            [Min(1f)] public float step;
            public Color lit;
            [Tooltip("Pips that are empty. Never glows.")]
            public Color empty;
            [Tooltip("Lost pips flash, pop and throw sparks, and the row settles.")]
            public bool popOnLoss;
            [Tooltip("Regained pips flash in.")]
            public bool flashOnGain;

            public Row(Sprite sprite, int count, Vector2 pipSize, float step, Color lit, Color empty, bool popOnLoss, bool flashOnGain)
            {
                this.sprite = sprite;
                this.count = count;
                this.pipSize = pipSize;
                this.step = step;
                this.lit = lit;
                this.empty = empty;
                this.popOnLoss = popOnLoss;
                this.flashOnGain = flashOnGain;
            }
        }

        [Header("Look")]
        [Tooltip("Lit pips and flashes are pushed this many stops into HDR so they bloom like the rest of the match.")]
        [Range(0f, 3f)] public float glowStops = 0.4f;
        [Tooltip("The pip that is part-way full shows the lit colour at this alpha.")]
        [Range(0f, 1f)] public float partialAlpha = 0.35f;
        public Color flashColor = Superficial35Palette.White;

        [Header("Rows")]
        public Row shield = new(null, 10, new Vector2(16f, 10f), 19f, Superficial35Palette.Blue, Superficial35Palette.Plum, true, true);
        public Row hull = new(null, 10, new Vector2(16f, 24f), 19f, Superficial35Palette.Red, Superficial35Palette.Plum, true, true);
        public Row charge = new(null, 10, new Vector2(16f, 6f), 19f, Superficial35Palette.Yellow, Superficial35Palette.Plum, false, false);
        [Tooltip("Shield pips while a broken shield recharges in the background.")]
        public Color shieldRebootingColor = Superficial35Palette.Ocean;

        [Header("Critical Hull")]
        [Tooltip("Share of hull left at which the hull pips start to pulse.")]
        [Range(0f, 1f)] public float criticalThreshold = 0.3f;
        [Tooltip("The hull pips step between their lit colour and this.")]
        public Color criticalPulseColor = Superficial35Palette.Wine;
        [Tooltip("Pulses a second at the threshold.")]
        [Min(0f)] public float criticalMinRate = 2f;
        [Tooltip("Pulses a second with almost no hull left.")]
        [Min(0f)] public float criticalMaxRate = 6f;

        [Header("Hit")]
        [Tooltip("A lost pip pops from this scale back to its own size as it fades to empty.")]
        [Range(1f, 2f)] public float popScale = 1.4f;
        [Min(0.01f)] public float popTime = 0.35f;
        [Tooltip("Seconds between pips when one hit takes several.")]
        [Min(0f)] public float popStagger = 0.03f;
        [Tooltip("The row settles from this scale on a hit.")]
        [Range(1f, 1.15f)] public float hitSettle = 1.1f;
        [Min(0.01f)] public float settleTime = 0.25f;

        [Header("Sparks")]
        [Min(0)] public int sparksPerPop = 4;
        [Tooltip("Spark size in reference pixels.")]
        [Min(1f)] public float sparkSize = 4f;
        [Tooltip("How far sparks fly, in reference pixels.")]
        [Min(0f)] public float sparkDistance = 18f;
        [Min(0.01f)] public float sparkTime = 0.3f;
        [Tooltip("Sparks kept per row; the oldest is reused when they run out.")]
        [Min(1)] public int sparkPoolSize = 16;

        [Header("Gain")]
        [Tooltip("A regained pip fades from the flash colour to lit over this long.")]
        [Min(0.01f)] public float flashTime = 0.25f;

        [Header("Shield Restored")]
        [Range(1f, 1.15f)] public float restoredSettle = 1.15f;
        [Tooltip("Seconds between pips as the restore flash sweeps along the row.")]
        [Min(0f)] public float restoredStagger = 0.02f;

        [Header("Weapon Ready")]
        [Tooltip("Seconds between pips as the ready flash sweeps along the row when the charge fills.")]
        [Min(0f)] public float readyStagger = 0.015f;

        [Header("Power-Up Pulse")]
        [Tooltip("Seconds between pips as an effect-coloured flash sweeps a row that a power-up changes.")]
        [Min(0f)] public float powerUpPulseStagger = 0.02f;
        [Range(1f, 1.15f)] public float powerUpPulseSettle = 1.08f;
        [Tooltip("While a power-up boosts a row, its lit pips breathe toward the effect colour this many times a second.")]
        [Min(0f)] public float powerUpBoostRate = 1.2f;
        [Tooltip("Least amount of effect colour in the breath (1 = solid effect colour).")]
        [Range(0f, 1f)] public float powerUpBoostMin = 0.5f;
        [Tooltip("Extra brightness, in stops, at the peak of each boost breath.")]
        [Range(0f, 3f)] public float powerUpBoostGlowStops = 1.5f;

        [Header("Entrance")]
        [Tooltip("Each pip grows in over this long on spawn and respawn.")]
        [Min(0.01f)] public float entranceTime = 0.28f;
        [Tooltip("Seconds between pips in a row.")]
        [Min(0f)] public float entrancePipStagger = 0.02f;
        [Tooltip("Seconds between rows (shield, hull, then charge).")]
        [Min(0f)] public float entranceRowStagger = 0.04f;
    }
}
