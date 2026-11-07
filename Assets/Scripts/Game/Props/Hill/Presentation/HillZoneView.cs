using CQC.Game.UI.Palette;
using DG.Tweening;
using Shapes;
using UnityEngine;

namespace CQC.Game.Props.Hill.Presentation
{
    /// <summary>
    /// The in-world look of a King of the Hill zone: a dashed ring at the scoring radius over a dark floor, in the mode
    /// colour while live and empty, the holder's colour (with pulses flowing outward) while someone scores, and blinking
    /// to a warning colour while contested. A pending hill shows dimmed with an activation ring filling in its centre; a
    /// Random hill shows its remaining life as an arc round the outside. Builds its Shapes parts in code from
    /// <see cref="HillZoneJuice"/>. Only draws: gameplay (<c>HillZone</c>) calls the setters.
    /// </summary>
    public sealed class HillZoneView : MonoBehaviour
    {
        private const int PulseCount = 3;
        private const int ShockCount = 2;

        [SerializeField] private HillZoneJuice juice;

        [Tooltip("Preview: the look shown.")]
        [SerializeField] private HillVisualState state = HillVisualState.Hidden;

        [Tooltip("The scoring radius the zone is drawn at, in world units.")]
        [SerializeField, Min(0.1f)] private float radius = 8f;

        [Tooltip("Colour of the mode, used while the hill is pending or neutral.")]
        [SerializeField] private Superficial35Swatch modeColour = Superficial35Swatch.Violet;

        [Tooltip("Preview: colour of the scorer holding the hill.")]
        [SerializeField] private Superficial35Swatch holderColour = Superficial35Swatch.Blue;

        [Tooltip("Preview: activation progress while pending, 0 = just picked, 1 = live.")]
        [SerializeField, Range(0f, 1f)] private float activation;

        [Tooltip("Preview: how much of the hill's life is left before it moves, 1 = full, 0 = moving. Below 0 = no life arc (Fixed hill).")]
        [SerializeField, Range(-0.01f, 1f)] private float life = -0.01f;

        [Tooltip("Sorting order of the zone; below ships and props.")]
        [SerializeField] private int sortingOrder = -3;

        private Disc m_Fill;
        private Disc m_Wash;
        private Disc m_Rim;
        private Disc m_Ring;
        private Disc m_Inner;
        private Disc m_Activation;
        private Disc m_ActivationTrack;
        private Disc m_Life;
        private Disc m_LifeTrack;
        private readonly Disc[] m_Pulses = new Disc[PulseCount];
        private readonly Disc[] m_Shocks = new Disc[ShockCount];
        private readonly float[] m_ShockStart = { -1f, -1f };
        private Color m_ShockTint;
        private Color m_Colour;          // ring colour, blended towards m_TargetColour
        private Color m_FromColour;
        private Color m_TargetColour;
        private float m_ColourBlend = 1f;
        private Color m_FlashTint;
        private float m_Flash;
        private float m_Presence;        // 0 = hidden, 1 = fully shown (appear / moved tween)
        private float m_Pending;         // 0 = live, 1 = pending (dims)
        private float m_Angle;
        private float m_PulseClock;
        private Tween m_PresenceTween;
        private Tween m_PendingTween;
        private Tween m_FlashTween;
        private bool m_Built;

        public HillVisualState State => state;
        public float Radius => radius;

        private void Awake() => Build();

        private void OnDestroy() {
            m_PresenceTween?.Kill();
            m_PendingTween?.Kill();
            m_FlashTween?.Kill();
        }

        public void SetRadius(float worldRadius) => radius = Mathf.Max(0.1f, worldRadius);

        public void SetModeColour(Superficial35Swatch swatch) {
            modeColour = swatch;
            RetargetColour(instant: !m_Built);
        }

        public void SetState(HillVisualState visualState) {
            Build();
            var previous = state;
            state = visualState;
            if (previous == visualState)
                return;

            // Going live from pending fires one shockwave: "it's on".
            if (previous == HillVisualState.Pending && visualState is HillVisualState.Neutral or HillVisualState.Held or HillVisualState.Contested)
                PlayShockwaves(Superficial35PaletteUtility.Get(modeColour), 1);

            TweenPending(visualState == HillVisualState.Pending);
            if (visualState == HillVisualState.Hidden)
                TweenPresence(0f, juice != null ? juice.movedTime : 0f, Ease.InCubic);
            else if (previous == HillVisualState.Hidden)
                Appear();
            RetargetColour(instant: previous == HillVisualState.Hidden);
        }

        /// <summary>Colour of the scorer holding the hill (team or pilot colour). Used while <see cref="HillVisualState.Held"/>.</summary>
        public void SetHolderColour(Superficial35Swatch swatch) {
            holderColour = swatch;
            RetargetColour(instant: false);
        }

        /// <summary>Activation progress while pending: 0 = just picked, 1 = live.</summary>
        public void SetActivationProgress(float progress01) => activation = Mathf.Clamp01(progress01);

        /// <summary>Life left before the hill moves: 1 = full, 0 = moving. Negative hides the life arc (Fixed hill).</summary>
        public void SetLifeProgress(float life01) => life = life01 < 0f ? -0.01f : Mathf.Clamp01(life01);

        /// <summary>One-shot: a scorer just took the hill. Two shockwaves and a flash in their colour.</summary>
        public void PlayCaptured(Superficial35Swatch holder) {
            holderColour = holder;
            RetargetColour(instant: false);
            if (juice == null)
                return;
            Color tint = Superficial35PaletteUtility.Get(holder);
            PlayShockwaves(tint, ShockCount);
            m_FlashTint = tint;
            m_FlashTween?.Kill();
            m_Flash = 1f;
            m_FlashTween = DOTween.To(() => m_Flash, v => m_Flash = v, 0f, juice.capturedFlashTime)
                .SetEase(Ease.OutCubic).SetLink(gameObject);
        }

        /// <summary>One-shot: the hill was scored out and closes; the view hides itself at the end.</summary>
        public void PlayMoved() {
            Build();
            PlayShockwaves(m_Colour, 1);
            state = HillVisualState.Hidden;
            TweenPending(false);
            TweenPresence(0f, juice != null ? juice.movedTime : 0f, Ease.InCubic);
        }

        private void Build() {
            if (m_Built)
                return;
            m_Built = true;

            m_Fill = MakeDisc("Floor", DiscType.Disc, sortingOrder - 2);
            m_Fill.BlendMode = ShapesBlendMode.Transparent;
            m_Fill.ColorMode = Disc.DiscColorMode.Radial;
            m_Wash = MakeDisc("Wash", DiscType.Disc, sortingOrder - 1);
            m_Rim = MakeDisc("Rim", DiscType.Ring, sortingOrder - 1);
            m_Rim.BlendMode = ShapesBlendMode.Transparent;
            m_Inner = MakeDisc("InnerRing", DiscType.Ring, sortingOrder);
            for (int i = 0; i < PulseCount; i++)
                m_Pulses[i] = MakeDisc("Pulse", DiscType.Ring, sortingOrder);
            m_Ring = MakeDisc("ZoneRing", DiscType.Ring, sortingOrder);
            m_Ring.Dashed = true;
            m_Ring.DashSpace = DashSpace.FixedCount;
            m_Ring.DashSnap = DashSnapping.Tiling;
            m_LifeTrack = MakeDisc("LifeTrack", DiscType.Ring, sortingOrder);
            m_Life = MakeDisc("Life", DiscType.Arc, sortingOrder);
            m_ActivationTrack = MakeDisc("ActivationTrack", DiscType.Ring, sortingOrder);
            m_Activation = MakeDisc("Activation", DiscType.Arc, sortingOrder);
            for (int i = 0; i < ShockCount; i++) {
                m_Shocks[i] = MakeDisc("Shockwave", DiscType.Ring, sortingOrder);
                m_Shocks[i].enabled = false;
            }

            m_Colour = m_FromColour = m_TargetColour = ColourFor(state);
            m_FlashTint = m_Colour;
            m_Presence = state == HillVisualState.Hidden ? 0f : 1f;
            m_Pending = state == HillVisualState.Pending ? 1f : 0f;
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

        private Color ColourFor(HillVisualState s) => Superficial35PaletteUtility.Get(s == HillVisualState.Held ? holderColour : modeColour);

        private void RetargetColour(bool instant) {
            if (!m_Built)
                return;
            m_FromColour = m_Colour;
            m_TargetColour = ColourFor(state);
            m_ColourBlend = instant || juice == null || juice.colourBlendTime <= 0f ? 1f : 0f;
            if (m_ColourBlend >= 1f)
                m_Colour = m_TargetColour;
        }

        private void Appear() {
            m_PresenceTween?.Kill();
            m_Presence = 0f;
            TweenPresence(1f, juice != null ? juice.appearTime : 0f, Ease.OutCubic);
        }

        private void TweenPresence(float target, float duration, Ease ease) {
            m_PresenceTween?.Kill();
            m_PresenceTween = null;
            if (duration <= 0f) {
                m_Presence = target;
                return;
            }
            m_PresenceTween = DOTween.To(() => m_Presence, v => m_Presence = v, target, duration)
                .SetEase(ease).SetLink(gameObject).OnComplete(() => m_PresenceTween = null);
        }

        private void TweenPending(bool pending) {
            m_PendingTween?.Kill();
            m_PendingTween = null;
            float target = pending ? 1f : 0f;
            if (juice == null) {
                m_Pending = target;
                return;
            }
            m_PendingTween = DOTween.To(() => m_Pending, v => m_Pending = v, target, 0.3f)
                .SetEase(pending ? Ease.InCubic : Ease.OutCubic).SetLink(gameObject).OnComplete(() => m_PendingTween = null);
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
            RetargetColour(instant: false);
            if (m_PresenceTween == null)
                m_Presence = state == HillVisualState.Hidden ? 0f : 1f;
            if (m_PendingTween == null)
                m_Pending = state == HillVisualState.Pending ? 1f : 0f;
        }

        private void LateUpdate() {
            if (juice == null)
                return;

            float time = Time.time;
            float dt = Time.deltaTime;
            transform.rotation = Quaternion.identity;

            if (m_ColourBlend < 1f) {
                m_ColourBlend = Mathf.Min(1f, m_ColourBlend + dt / Mathf.Max(0.01f, juice.colourBlendTime));
                float e = 1f - (1f - m_ColourBlend) * (1f - m_ColourBlend) * (1f - m_ColourBlend);
                m_Colour = Color.Lerp(m_FromColour, m_TargetColour, e);
            }

            bool shown = m_Presence > 0.001f;
            SetPartsEnabled(shown);
            UpdateShocks(time);
            if (!shown)
                return;

            float appear = juice.appearScale <= 1f || m_Presence >= 1f ? 1f : Mathf.Lerp(juice.appearScale, 1f, m_Presence);
            float r = radius * appear;
            float presence = m_Presence;
            float dim = Mathf.Lerp(1f, juice.pendingDim, m_Pending) * presence;

            bool contested = state == HillVisualState.Contested;
            bool held = state == HillVisualState.Held;
            // Contested: the inner ring turns the warning colour and the dashed ring blinks between it and the hill's colour.
            Color warning = Superficial35PaletteUtility.Get(juice.contestedColour);
            Color tint = m_Colour;
            if (contested && Mathf.Repeat(time * juice.contestedBlinkRate, 1f) < juice.contestedDuty)
                tint = warning;
            tint = Color.Lerp(tint, m_FlashTint, m_Flash);
            Color innerTint = contested ? warning : tint;

            float breath = 1f - juice.ringBreath * 0.5f * (1f + Mathf.Sin(time * 2f * Mathf.PI / Mathf.Max(0.05f, juice.ringBreathTime)));
            float glow = (juice.ringGlow * breath + m_Flash * juice.capturedFlash) * dim;

            float spin = contested ? juice.contestedSpin : held ? juice.heldSpin : juice.neutralSpin;
            m_Angle = Mathf.Repeat(m_Angle + spin * 360f * dt, 360f);
            m_Ring.transform.localRotation = Quaternion.Euler(0f, 0f, m_Angle);
            m_Ring.Radius = r;
            m_Ring.Thickness = r * juice.ringThickness;
            m_Ring.DashSize = juice.ringDashes;
            m_Ring.DashSpacing = juice.ringDashGap;
            m_Ring.Color = Emissive(tint, glow, 1f);

            m_Inner.Radius = r * juice.innerRadius;
            m_Inner.Thickness = r * (contested ? juice.contestedInnerThickness : juice.innerThickness);
            m_Inner.Color = Emissive(innerTint, glow, contested ? juice.contestedInnerAlpha : juice.innerAlpha);

            // The floor and rim are dark and drawn normally (not added), so the zone reads on the bright nebula too.
            Color shade = Superficial35PaletteUtility.Nearest(m_Colour * juice.fillShade);
            m_Fill.Radius = r;
            m_Fill.ColorInner = WithAlpha(shade, juice.fillCentreAlpha * presence);
            m_Fill.ColorOuter = WithAlpha(shade, juice.fillEdgeAlpha * presence);

            float ringThickness = r * juice.ringThickness;
            float rimThickness = r * juice.rimThickness;
            m_Rim.enabled = rimThickness > 0f;
            m_Rim.Radius = r + (ringThickness + rimThickness) * 0.5f;
            m_Rim.Thickness = rimThickness;
            m_Rim.Color = WithAlpha(Superficial35PaletteUtility.Get(juice.rimColour), juice.rimAlpha * presence);

            float wash = (held ? juice.heldWashAlpha : 0f) + juice.capturedWashAlpha * m_Flash;
            m_Wash.enabled = wash > 0.001f;
            m_Wash.Radius = r;
            m_Wash.Color = Emissive(Color.Lerp(m_Colour, m_FlashTint, m_Flash), 1f, wash * presence);

            UpdatePulses(dt, r, tint, glow, held);
            UpdateActivation(time, presence);
            UpdateLife(time, r, tint, presence);
        }

        private void SetPartsEnabled(bool on) {
            m_Fill.enabled = on;
            m_Rim.enabled = on;
            m_Ring.enabled = on;
            m_Inner.enabled = on;
            if (on)
                return;
            m_Wash.enabled = false;
            m_Activation.enabled = false;
            m_ActivationTrack.enabled = false;
            m_Life.enabled = false;
            m_LifeTrack.enabled = false;
            for (int i = 0; i < PulseCount; i++)
                m_Pulses[i].enabled = false;
        }

        // Rings flowing outward from the centre while someone scores: points are coming out of the hill.
        private void UpdatePulses(float dt, float r, Color tint, float glow, bool held) {
            bool on = held && juice.pulseInterval > 0f;
            float cycle = juice.pulseInterval * PulseCount;
            if (on)
                m_PulseClock = Mathf.Repeat(m_PulseClock + dt, cycle);

            for (int i = 0; i < PulseCount; i++) {
                float t = (m_PulseClock - i * juice.pulseInterval) / Mathf.Max(0.01f, juice.pulseDuration);
                if (t < 0f)
                    t += cycle / Mathf.Max(0.01f, juice.pulseDuration);
                bool visible = on && t < 1f;
                m_Pulses[i].enabled = visible;
                if (!visible)
                    continue;

                float eased = 1f - (1f - t) * (1f - t);
                float fade = Mathf.Sin(t * Mathf.PI);
                m_Pulses[i].Radius = r * Mathf.Lerp(juice.pulseStart, juice.innerRadius, eased);
                m_Pulses[i].Thickness = r * juice.pulseThickness;
                m_Pulses[i].Color = Emissive(tint, glow, juice.pulseAlpha * fade);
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

        private void UpdateActivation(float time, float presence) {
            bool show = state == HillVisualState.Pending;
            m_Activation.enabled = show;
            m_ActivationTrack.enabled = show;
            if (!show)
                return;

            float alpha = presence;
            if (activation > juice.activationWarnFrom && juice.activationWarnFrom < 1f) {
                float urgency = (activation - juice.activationWarnFrom) / (1f - juice.activationWarnFrom);
                float rate = Mathf.Lerp(1f, juice.activationWarnFlashRate, urgency);
                alpha *= 0.55f + 0.45f * Mathf.Cos(time * rate * 2f * Mathf.PI);
            }

            // Fills clockwise from the top: the hill goes live when the ring closes.
            Color mode = Superficial35PaletteUtility.Get(modeColour);
            float top = 0.5f * Mathf.PI;
            m_Activation.Radius = juice.activationRadius;
            m_Activation.Thickness = juice.activationThickness;
            m_Activation.AngRadiansStart = top - activation * 2f * Mathf.PI;
            m_Activation.AngRadiansEnd = top;
            m_Activation.Color = Emissive(mode, juice.activationGlow, alpha);

            m_ActivationTrack.Radius = juice.activationRadius;
            m_ActivationTrack.Thickness = juice.activationThickness;
            m_ActivationTrack.Color = Emissive(mode, juice.activationGlow, juice.activationTrackAlpha * presence);
        }

        // Drains anticlockwise from full: when it empties the hill moves.
        private void UpdateLife(float time, float r, Color tint, float presence) {
            bool show = life >= 0f && state != HillVisualState.Pending;
            m_Life.enabled = show;
            m_LifeTrack.enabled = show;
            if (!show)
                return;

            float alpha = presence;
            if (life < juice.lifeWarnBelow)
                alpha *= 0.55f + 0.45f * Mathf.Cos(time * juice.lifeWarnFlashRate * 2f * Mathf.PI);

            float top = 0.5f * Mathf.PI;
            float lr = r * juice.lifeRadius;
            m_Life.Radius = lr;
            m_Life.Thickness = r * juice.lifeThickness;
            m_Life.AngRadiansStart = top;
            m_Life.AngRadiansEnd = top + life * 2f * Mathf.PI;
            m_Life.Color = Emissive(tint, juice.lifeGlow, alpha);

            m_LifeTrack.Radius = lr;
            m_LifeTrack.Thickness = r * juice.lifeThickness;
            m_LifeTrack.Color = Emissive(tint, juice.lifeGlow, juice.lifeTrackAlpha * presence);
        }

        private static Color WithAlpha(Color c, float alpha) => new(c.r, c.g, c.b, alpha);

        private static Color Emissive(Color swatch, float glow, float alpha) =>
            new(swatch.r * glow, swatch.g * glow, swatch.b * glow, alpha);
    }
}
