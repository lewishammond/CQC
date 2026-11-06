using CQC.Game.UI.Palette;
using DG.Tweening;
using Shapes;
using UnityEngine;

namespace CQC.Game.Props.CTF.Presentation
{
    /// <summary>
    /// The in-world look of a team's flag base: a dashed ring in the team colour at the capture radius over a floor that
    /// glows towards the edge, with ripples drawing inward while the team's flag is home ("bring it here"). It dims while
    /// the flag is away (the team cannot score yet), shows the countdown to the flag spawning, and lights up with two
    /// shockwaves when a capture is scored. Builds its Shapes parts in code from <see cref="FlagBaseJuice"/>.
    /// Only draws: gameplay (<c>FlagBase</c>) calls the setters.
    /// </summary>
    public sealed class FlagBaseView : MonoBehaviour
    {
        private const int RippleCount = 2;
        private const int ShockCount = 2;

        [SerializeField] private FlagBaseJuice juice;

        [Tooltip("The team colour of the pad.")]
        [SerializeField] private Superficial35Swatch teamColour = Superficial35Swatch.Blue;

        [Tooltip("The capture radius the pad is drawn at, in world units.")]
        [SerializeField, Min(0.1f)] private float radius = 6f;

        [Tooltip("Preview: whether the team's own flag is away from the base.")]
        [SerializeField] private bool flagAway;

        [Tooltip("Preview: countdown to the flag spawning, 0 = just started, 1 = spawning now, below 0 = hidden.")]
        [SerializeField, Range(-0.01f, 1f)] private float countdown = -0.01f;

        [Tooltip("Sorting order of the pad. Below the flag's stand rings (-1) so the flag draws over it.")]
        [SerializeField] private int sortingOrder = -3;

        private Disc m_Fill;
        private Disc m_Wash;
        private Disc m_Rim;
        private Disc m_Ring;
        private Disc m_Inner;
        private Disc m_Countdown;
        private Disc m_CountdownTrack;
        private readonly Disc[] m_Ripples = new Disc[RippleCount];
        private readonly Disc[] m_Shocks = new Disc[ShockCount];
        private readonly float[] m_ShockStart = { -1f, -1f };
        private Tween m_AwayTween;
        private Tween m_FlashTween;
        private Color m_Tint;
        private Color m_ShockTint;
        private Color m_FlashTint;
        private float m_Away;
        private float m_Flash;
        private float m_Angle;
        private float m_RippleClock;
        private bool m_Built;

        public Superficial35Swatch TeamColour => teamColour;
        public float Radius => radius;
        public bool FlagAway => flagAway;
        public float Countdown => countdown;

        private void Awake() => Build();

        private void OnDestroy() {
            m_AwayTween?.Kill();
            m_FlashTween?.Kill();
        }

        /// <summary>Sets the team colour of the pad.</summary>
        public void SetTeamColour(Superficial35Swatch swatch) {
            teamColour = swatch;
            m_Tint = Superficial35PaletteUtility.Get(swatch);
        }

        /// <summary>Sets the capture radius the pad is drawn at, in world units.</summary>
        public void SetRadius(float worldRadius) => radius = Mathf.Max(0.1f, worldRadius);

        /// <summary>Whether the team's own flag is away (carried, dropped or respawning). The pad dims while it is.</summary>
        public void SetFlagAway(bool away) {
            if (away == flagAway && m_AwayTween == null)
                return;
            flagAway = away;
            FadeAway(away, instant: false);
        }

        /// <summary>
        /// Shows the countdown to the flag spawning: 0 = just started, 1 = spawning now. Negative hides it. Going from a
        /// running countdown to hidden fires a spawn shockwave.
        /// </summary>
        public void SetCountdown(float progress01) {
            bool wasRunning = countdown >= 0f;
            countdown = progress01 < 0f ? -0.01f : Mathf.Clamp01(progress01);
            if (wasRunning && countdown < 0f)
                PlayShockwaves(m_Tint, 1);
        }

        /// <summary>A capture was scored at this base: the pad lights up in <paramref name="scorerColour"/> and fires two shockwaves.</summary>
        public void PlayScored(Superficial35Swatch scorerColour) {
            if (juice == null)
                return;
            Color tint = Superficial35PaletteUtility.Get(scorerColour);
            PlayShockwaves(tint, ShockCount);
            m_FlashTint = tint;
            m_FlashTween?.Kill();
            m_Flash = 1f;
            m_FlashTween = DOTween.To(() => m_Flash, v => m_Flash = v, 0f, juice.scoredFlashTime)
                .SetEase(Ease.OutCubic).SetLink(gameObject);
        }

        private void Build() {
            if (m_Built)
                return;
            m_Built = true;
            m_Tint = Superficial35PaletteUtility.Get(teamColour);
            m_FlashTint = m_Tint;
            m_Away = flagAway ? 1f : 0f;

            m_Fill = MakeDisc("Floor", DiscType.Disc, sortingOrder - 2);
            m_Fill.BlendMode = ShapesBlendMode.Transparent;
            m_Fill.ColorMode = Disc.DiscColorMode.Radial;
            m_Wash = MakeDisc("ScoredWash", DiscType.Disc, sortingOrder - 1);
            m_Wash.enabled = false;
            m_Rim = MakeDisc("Rim", DiscType.Ring, sortingOrder - 1);
            m_Rim.BlendMode = ShapesBlendMode.Transparent;
            m_Inner = MakeDisc("InnerRing", DiscType.Ring, sortingOrder);
            for (int i = 0; i < RippleCount; i++)
                m_Ripples[i] = MakeDisc("Ripple", DiscType.Ring, sortingOrder);
            m_Ring = MakeDisc("CaptureRing", DiscType.Ring, sortingOrder);
            m_Ring.Dashed = true;
            m_Ring.DashSpace = DashSpace.FixedCount;
            m_Ring.DashSnap = DashSnapping.Tiling;
            m_CountdownTrack = MakeDisc("CountdownTrack", DiscType.Ring, sortingOrder);
            m_Countdown = MakeDisc("Countdown", DiscType.Arc, sortingOrder);
            for (int i = 0; i < ShockCount; i++) {
                m_Shocks[i] = MakeDisc("Shockwave", DiscType.Ring, sortingOrder);
                m_Shocks[i].enabled = false;
            }
        }

        private Disc MakeDisc(string partName, DiscType type, int order) {
            var go = new GameObject(partName);
            go.transform.SetParent(transform, false);
            var disc = go.AddComponent<Disc>();
            disc.Type = type;
            disc.BlendMode = ShapesBlendMode.Additive;
            disc.SortingOrder = order;
            return disc;
        }

        private void FadeAway(bool away, bool instant) {
            m_AwayTween?.Kill();
            m_AwayTween = null;
            float target = away ? 1f : 0f;
            if (instant || juice == null) {
                m_Away = target;
                return;
            }
            m_AwayTween = DOTween.To(() => m_Away, v => m_Away = v, target, juice.awayFadeTime)
                .SetEase(away ? Ease.InCubic : Ease.OutCubic).SetLink(gameObject)
                .OnComplete(() => m_AwayTween = null);
        }

        private void PlayShockwaves(Color tint, int count) {
            if (juice == null)
                return;
            m_ShockTint = tint;
            float now = Time.time;
            for (int i = 0; i < ShockCount; i++)
                m_ShockStart[i] = i < count ? now + i * juice.shockGap : -1f;
        }

        // Lets the preview fields be dragged in the Inspector.
        private void OnValidate() {
            if (!Application.isPlaying || !m_Built)
                return;
            m_Tint = Superficial35PaletteUtility.Get(teamColour);
            if (m_AwayTween == null && Mathf.Abs(m_Away - (flagAway ? 1f : 0f)) > 0.001f)
                FadeAway(flagAway, instant: false);
        }

        private void LateUpdate() {
            if (juice == null)
                return;

            float time = Time.time;
            float dt = Time.deltaTime;
            transform.rotation = Quaternion.identity;

            float breath = 1f - juice.ringBreath * 0.5f * (1f + Mathf.Sin(time * 2f * Mathf.PI / Mathf.Max(0.05f, juice.ringBreathTime)));
            float dim = Mathf.Lerp(1f, juice.awayDim, m_Away);
            float flash = m_Flash * juice.scoredFlash;
            Color tint = Color.Lerp(m_Tint, m_FlashTint, m_Flash);
            float glow = (juice.ringGlow * breath + flash) * dim;

            float spin = Mathf.Lerp(juice.ringSpin, juice.awaySpin, m_Away);
            m_Angle = Mathf.Repeat(m_Angle + spin * 360f * dt, 360f);
            m_Ring.transform.localRotation = Quaternion.Euler(0f, 0f, m_Angle);
            m_Ring.Radius = radius;
            m_Ring.Thickness = radius * juice.ringThickness;
            m_Ring.DashSize = juice.ringDashes;
            m_Ring.DashSpacing = juice.ringDashGap;
            m_Ring.Color = Emissive(tint, glow, 1f);

            m_Inner.Radius = radius * juice.innerRadius;
            m_Inner.Thickness = radius * juice.innerThickness;
            m_Inner.Color = Emissive(tint, glow, juice.innerAlpha);

            // The floor and rim are dark and drawn normally (not added), so the base reads on the bright nebula too.
            Color shade = Superficial35PaletteUtility.Nearest(m_Tint * juice.fillShade);
            m_Fill.Radius = radius;
            m_Fill.ColorInner = WithAlpha(shade, juice.fillCentreAlpha);
            m_Fill.ColorOuter = WithAlpha(shade, juice.fillEdgeAlpha);

            float ringThickness = radius * juice.ringThickness;
            float rimThickness = radius * juice.rimThickness;
            m_Rim.enabled = rimThickness > 0f;
            m_Rim.Radius = radius + (ringThickness + rimThickness) * 0.5f;
            m_Rim.Thickness = rimThickness;
            m_Rim.Color = WithAlpha(Superficial35PaletteUtility.Get(juice.rimColour), juice.rimAlpha);

            m_Wash.enabled = m_Flash > 0.001f;
            m_Wash.Radius = radius;
            m_Wash.Color = Emissive(m_FlashTint, 1f, juice.scoredWashAlpha * m_Flash);

            UpdateRipples(dt, tint, glow);
            UpdateShocks(time);
            UpdateCountdown(time);
        }

        // Rings drawing in from the edge while the team's flag is home: this is where you bring the enemy flag.
        private void UpdateRipples(float dt, Color tint, float glow) {
            float show = 1f - m_Away;
            bool on = juice.rippleInterval > 0f && show > 0.01f;
            if (on)
                m_RippleClock = Mathf.Repeat(m_RippleClock + dt, juice.rippleInterval * RippleCount);

            for (int i = 0; i < RippleCount; i++) {
                float t = (m_RippleClock - i * juice.rippleInterval) / Mathf.Max(0.01f, juice.rippleDuration);
                if (t < 0f)
                    t += juice.rippleInterval * RippleCount / Mathf.Max(0.01f, juice.rippleDuration);
                bool visible = on && t < 1f;
                m_Ripples[i].enabled = visible;
                if (!visible)
                    continue;

                float eased = t * t * (3f - 2f * t);
                float fade = Mathf.Sin(t * Mathf.PI);
                m_Ripples[i].Radius = radius * Mathf.Lerp(juice.innerRadius, juice.rippleEnd, eased);
                m_Ripples[i].Thickness = radius * juice.rippleThickness;
                m_Ripples[i].Color = Emissive(tint, glow, juice.rippleAlpha * fade * show);
            }
        }

        private void UpdateShocks(float time) {
            for (int i = 0; i < ShockCount; i++) {
                float start = m_ShockStart[i];
                float t = start < 0f ? -1f : (time - start) / Mathf.Max(0.01f, juice.shockDuration);
                bool visible = t >= 0f && t < 1f;
                m_Shocks[i].enabled = visible;
                if (t >= 1f)
                    m_ShockStart[i] = -1f;
                if (!visible)
                    continue;

                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                float scale = i == 0 ? 1f : 0.75f;
                m_Shocks[i].Radius = radius * Mathf.Lerp(juice.shockStartRadius, juice.shockEndRadius * scale, eased);
                m_Shocks[i].Thickness = radius * juice.shockThickness * (1f - t);
                m_Shocks[i].Color = Emissive(m_ShockTint, juice.shockGlow, 1f - t * t);
            }
        }

        private void UpdateCountdown(float time) {
            bool show = countdown >= 0f;
            m_Countdown.enabled = show;
            m_CountdownTrack.enabled = show;
            if (!show)
                return;

            float alpha = 1f;
            if (countdown > juice.countdownWarnFrom && juice.countdownWarnFrom < 1f) {
                float urgency = (countdown - juice.countdownWarnFrom) / (1f - juice.countdownWarnFrom);
                float rate = Mathf.Lerp(1f, juice.countdownWarnFlashRate, urgency);
                alpha = 0.55f + 0.45f * Mathf.Cos(time * rate * 2f * Mathf.PI);
            }

            // Fills clockwise from the top: the flag arrives when the ring closes.
            float top = 0.5f * Mathf.PI;
            m_Countdown.Radius = juice.countdownRadius;
            m_Countdown.Thickness = juice.countdownThickness;
            m_Countdown.AngRadiansStart = top - countdown * 2f * Mathf.PI;
            m_Countdown.AngRadiansEnd = top;
            m_Countdown.Color = Emissive(m_Tint, juice.countdownGlow, alpha);

            m_CountdownTrack.Radius = juice.countdownRadius;
            m_CountdownTrack.Thickness = juice.countdownThickness;
            m_CountdownTrack.Color = Emissive(m_Tint, juice.countdownGlow, juice.countdownTrackAlpha);
        }

        private static Color WithAlpha(Color c, float alpha) => new(c.r, c.g, c.b, alpha);

        private static Color Emissive(Color swatch, float glow, float alpha) =>
            new(swatch.r * glow, swatch.g * glow, swatch.b * glow, alpha);
    }
}
