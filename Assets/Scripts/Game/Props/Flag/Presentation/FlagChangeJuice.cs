using System;
using UnityEngine;

namespace CQC.Game.Props.CTF.Presentation
{
    /// <summary>What happens on screen when the flag changes from one state to another. One of these per change on <see cref="FlagJuice"/>.</summary>
    [Serializable]
    public sealed class FlagChangeJuice
    {
        public enum StandMotion
        {
            /// <summary>The stand rings just fade in or out.</summary>
            Fade,
            /// <summary>The stand rings start wide and slam in onto the stand.</summary>
            SlamIn,
            /// <summary>The stand rings blow outward and fade away.</summary>
            BlowOut,
        }

        [Tooltip("Seconds the whole change takes (grow or shrink, rings, switch-on).")]
        [Min(0.01f)] public float duration = 0.3f;
        [Tooltip("How hard the hologram glitches at the start of the change. 0 = none, 1 = full static.")]
        [Range(0f, 1f)] public float glitch = 0.5f;
        [Tooltip("How long the glitch takes to die away, in seconds.")]
        [Min(0f)] public float glitchTime = 0.2f;
        [Tooltip("How bright the white flash is at the start of the change. 0 = none.")]
        [Range(0f, 1f)] public float flash = 0.5f;
        [Tooltip("How much the hologram overshoots its new size and springs back. 0 = no bounce, 3 = very bouncy.")]
        [Range(0f, 4f)] public float sizeBounce = 1.7f;
        [Tooltip("Fire a ring of the team colour outward from the flag.")]
        public bool burstRing;
        [Tooltip("Switch the hologram on like an old TV (dot, line, picture), as if it just arrived.")]
        public bool switchOn;
        [Tooltip("What the stand rings do.")]
        public StandMotion stand = StandMotion.Fade;
    }
}
