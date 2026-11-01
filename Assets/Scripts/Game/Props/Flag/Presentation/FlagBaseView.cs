using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Props.CTF.Presentation
{
    /// <summary>
    /// The in-world look of a team's flag base: a pad in the team colour at the capture radius, a "flag away" look while
    /// the team's own flag is not home (so the team can see it cannot score yet), and the countdown to the flag spawning.
    /// Only draws: gameplay (<c>FlagBase</c>) calls the setters.
    /// </summary>
    public sealed class FlagBaseView : MonoBehaviour
    {
        [Tooltip("The team colour of the pad.")]
        [SerializeField] private Superficial35Swatch teamColour = Superficial35Swatch.Blue;

        [Tooltip("The capture radius the pad is drawn at, in world units.")]
        [SerializeField, Min(0.1f)] private float radius = 6f;

        [Tooltip("Preview: whether the team's own flag is away from the base.")]
        [SerializeField] private bool flagAway;

        [Tooltip("Preview: countdown to the flag spawning, 0 = just started, 1 = spawning now, below 0 = hidden.")]
        [SerializeField, Range(-0.01f, 1f)] private float countdown = -0.01f;

        public Superficial35Swatch TeamColour => teamColour;
        public float Radius => radius;
        public bool FlagAway => flagAway;
        public float Countdown => countdown;

        /// <summary>Sets the team colour of the pad.</summary>
        public void SetTeamColour(Superficial35Swatch swatch) => teamColour = swatch;

        /// <summary>Sets the capture radius the pad is drawn at, in world units.</summary>
        public void SetRadius(float worldRadius) => radius = Mathf.Max(0.1f, worldRadius);

        /// <summary>Whether the team's own flag is away (carried, dropped or respawning). The pad dims while it is.</summary>
        public void SetFlagAway(bool away) => flagAway = away;

        /// <summary>Shows the countdown to the flag spawning: 0 = just started, 1 = spawning now. Negative hides it.</summary>
        public void SetCountdown(float progress01) => countdown = progress01 < 0f ? -0.01f : Mathf.Clamp01(progress01);
    }
}
