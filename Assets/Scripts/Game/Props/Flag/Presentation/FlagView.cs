using CQC.Game.UI.Palette;
using DG.Tweening;
using Shapes;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Props.CTF.Presentation
{
    /// <summary>
    /// The flag's look: the power-up hologram (CQC/PowerUp/Hologram) showing the flag icon in the team colour.
    /// Docked shows a stand ring under it, Dropped blinks and pings rings outward, Carried shrinks and glows hotter.
    /// Only draws: gameplay code calls <see cref="SetState"/> and <see cref="SetTeamColour"/>. Tunables live on <see cref="FlagJuice"/>.
    /// </summary>
    public sealed class FlagView : MonoBehaviour
    {
        [NoAutoStaticsCleanup] private static readonly int s_IconId = Shader.PropertyToID("_IconTex");
        [NoAutoStaticsCleanup] private static readonly int s_TintId = Shader.PropertyToID("_Tint");
        [NoAutoStaticsCleanup] private static readonly int s_EmissionId = Shader.PropertyToID("_Emission");
        [NoAutoStaticsCleanup] private static readonly int s_PowerOnId = Shader.PropertyToID("_PowerOn");
        [NoAutoStaticsCleanup] private static readonly int s_GlitchId = Shader.PropertyToID("_Glitch");
        [NoAutoStaticsCleanup] private static readonly int s_FlashId = Shader.PropertyToID("_Flash");
        [NoAutoStaticsCleanup] private static readonly int s_DimId = Shader.PropertyToID("_Dim");
        [NoAutoStaticsCleanup] private static readonly int s_IconAlphaId = Shader.PropertyToID("_IconAlpha");
        [NoAutoStaticsCleanup] private static readonly int s_RechargeAlphaId = Shader.PropertyToID("_RechargeAlpha");
        [NoAutoStaticsCleanup] private static readonly int s_DashSpinId = Shader.PropertyToID("_DashSpin");

        [SerializeField] private FlagJuice juice;

        [Tooltip("The team colour. The icon is the same for every team; only this changes.")]
        [SerializeField] private Superficial35Swatch teamColour = Superficial35Swatch.Red;

        [Tooltip("The look the flag starts with. Change it in Play Mode to preview each state.")]
        [SerializeField] private FlagVisualState state = FlagVisualState.Docked;

        [Tooltip("Reset countdown shown while Dropped: 0 = just started, 1 = resetting now, below 0 = hidden. Drag it in Play Mode to preview.")]
        [SerializeField, Range(-0.01f, 1f)] private float resetProgress = -0.01f;

        [SerializeField] private Sprite icon;

        [Header("Parts")]
        [SerializeField, Tooltip("Parent of every visual. Kept upright when the juice says so.")]
        private Transform visuals;
        [SerializeField, Tooltip("Quad with the CQC/PowerUp/Hologram material.")]
        private Renderer hologram;
        [SerializeField, Tooltip("Shapes Disc (Ring): the solid stand ring shown while docked.")]
        private Disc standRing;
        [SerializeField, Tooltip("Shapes Disc (Ring, dashed): the turning outer stand ring shown while docked.")]
        private Disc standOuterRing;
        [SerializeField, Tooltip("Shapes Disc (Ring): pings outward while dropped.")]
        private Disc ping;
        [SerializeField, Tooltip("Shapes Disc (Ring): bursts outward on pick-up and return.")]
        private Disc burst;
        [SerializeField, Tooltip("Shapes Disc (Arc): the reset countdown round a loose flag.")]
        private Disc resetTimer;
        [SerializeField, Tooltip("Shapes Disc (Ring): the faint track behind the reset countdown.")]
        private Disc resetTimerTrack;

        private MaterialPropertyBlock m_Block;
        private Sequence m_Change;
        private Tween m_BurstTween;
        private FlagVisualState m_Shown;
        private Color m_Tint;
        private float m_Size = 1f;
        private float m_Glow;
        private float m_Glitch;
        private float m_Flash;
        private float m_StandFade;
        private float m_StandReach = 1f;
        private float m_PowerOn = 1f;
        private float m_NextBlip;
        private float m_BlipStart = -1f;
        private float m_PingClock;
        private float m_StandAngle;
        private bool m_Started;
        private float m_CaptureGlow;
        private Color m_CaptureScorer;
        private Vector3 m_VisualsHome;

        /// <summary>The look the flag is showing.</summary>
        public FlagVisualState State => state;

        private void Awake() {
            m_Block = new MaterialPropertyBlock();
            standRing.Type = DiscType.Ring;
            standOuterRing.Type = DiscType.Ring;
            ping.Type = DiscType.Ring;
            burst.Type = DiscType.Ring;
            burst.enabled = false;
            resetTimer.Type = DiscType.Arc;
            resetTimerTrack.Type = DiscType.Ring;
            // Start hidden; LateUpdate shows and sizes them only in the states that use them.
            resetTimer.enabled = false;
            resetTimerTrack.enabled = false;
            ping.enabled = false;
            m_VisualsHome = visuals.localPosition;
            ApplyTeamColour();
        }

        private void Start() {
            m_Started = true;
            ShowState(state, instant: true);
        }

        /// <summary>Changes the look. Docked is the team base stand, Dropped is loose in the arena, Carried follows a ship.</summary>
        public void SetState(FlagVisualState newState, bool instant = false) {
            state = newState;
            if (m_Started && newState != m_Shown)
                ShowState(newState, instant);
        }

        /// <summary>Sets the team colour of the hologram and the rings.</summary>
        public void SetTeamColour(Superficial35Swatch swatch) {
            teamColour = swatch;
            if (m_Block != null)
                ApplyTeamColour();
        }

        /// <summary>
        /// Shows the countdown to the flag going back to base, while it is Dropped.
        /// 0 = just started, 1 = resetting now. A negative value hides the countdown.
        /// </summary>
        public void SetResetProgress(float progress01) {
            resetProgress = progress01 < 0f ? -0.01f : Mathf.Clamp01(progress01);
        }

        /// <summary>Hides the reset countdown.</summary>
        public void HideResetTimer() => resetProgress = -0.01f;

        /// <summary>Raised when the capture animation started by <see cref="PlayCapture"/> has finished and the flag is
        /// hidden. Gameplay then moves the flag home and starts the respawn countdown.</summary>
        public event System.Action CaptureFinished;

        /// <summary>
        /// Plays the capture: the flag locks in just inside the scoring base round <paramref name="baseCentre"/> (world
        /// space, kept clear of that team's own flag), flashes with a burst in <paramref name="scorerColour"/> and beams
        /// out. Ends hidden in <see cref="FlagVisualState.Respawning"/>
        /// and raises <see cref="CaptureFinished"/>. Gameplay must stop moving the flag while this plays.
        /// </summary>
        public void PlayCapture(Vector2 baseCentre, Superficial35Swatch scorerColour) {
            m_Change?.Kill();
            m_CaptureGlow = GlowOf(m_Shown);
            state = m_Shown = FlagVisualState.Captured;
            m_BlipStart = -1f;
            m_CaptureScorer = Superficial35PaletteUtility.Get(scorerColour);

            // Locks in where it crossed into the base, pulled in a little, but kept clear of that team's own flag.
            Vector3 from = visuals.position;
            Vector2 offset = (Vector2)from - baseCentre;
            float distance = offset.magnitude;
            Vector2 direction = distance > 0.001f ? offset / distance : Vector2.down;
            Vector2 land = baseCentre + direction * Mathf.Max(juice.captureKeepClear, distance * (1f - juice.captureZipToCentre));
            var to = new Vector3(land.x, land.y, from.z);
            float zip = juice.captureZipTime;
            m_Change = DOTween.Sequence().SetLink(gameObject)
                .Append(visuals.DOMove(to, zip).SetEase(Ease.OutCubic))
                .Join(DOTween.To(() => m_Size, v => m_Size = v, juice.captureSize, zip).SetEase(Ease.OutBack, juice.captureSizeBounce))
                .Join(DOTween.To(() => m_StandFade, v => m_StandFade = v, 0f, zip))
                .AppendCallback(LandCapture)
                .Append(DOTween.To(() => m_Flash, v => m_Flash = v, 0f, juice.captureHoldTime).SetEase(Ease.OutCubic))
                .Join(DOTween.To(() => m_Glitch, v => m_Glitch = v, 0f, juice.captureHoldTime))
                .Append(DOTween.To(() => m_PowerOn, v => m_PowerOn = v, 0f, juice.captureBeamOutTime).SetEase(Ease.InCubic))
                .Join(DOTween.To(() => m_Glitch, v => m_Glitch = v, juice.captureBeamOutGlitch, juice.captureBeamOutTime))
                .OnComplete(FinishCapture);
        }

        // The flag hits the middle of the scoring base: flash, colour flip, big burst.
        private void LandCapture() {
            m_Flash = 1f;
            m_Glitch = 0.4f;
            m_CaptureGlow = juice.captureGlow;
            if (juice.captureTakesScorerColour)
                m_Tint = m_CaptureScorer;
            if (juice.captureBurstScale > 0f)
                PlayBurst(m_CaptureScorer, juice.captureBurstScale);
        }

        private void FinishCapture() {
            m_Change = null;
            HideForRespawn();
            CaptureFinished?.Invoke();
        }

        private void HideForRespawn() {
            state = m_Shown = FlagVisualState.Respawning;
            visuals.localPosition = m_VisualsHome;
            m_Size = juice.dockedSize;
            m_PowerOn = 0f;
            m_Glitch = 0f;
            m_Flash = 0f;
            m_StandFade = 0f;
            m_StandReach = 1f;
            m_Tint = Superficial35PaletteUtility.Get(teamColour);
        }

        /// <summary>Brings a hidden (Respawning) flag back on its stand with the power-on juice.</summary>
        public void PlayRespawn() => SetState(FlagVisualState.Docked);

        // Lets the state and colour be previewed from the Inspector in Play Mode.
        private void OnValidate() {
            if (!Application.isPlaying) {
                ApplyEditModeLook();
                return;
            }
            if (!m_Started)
                return;

            ApplyTeamColour();
            if (state != m_Shown)
                ShowState(state, instant: false);
        }

        // Outside Play Mode nothing animates, so give the stand rings their resting docked look in the team colour.
        private void ApplyEditModeLook() {
            if (juice == null || standRing == null || standOuterRing == null)
                return;

            Color tint = Superficial35PaletteUtility.Get(teamColour);
            standRing.Radius = juice.standRadius;
            standRing.Thickness = juice.standThickness;
            standRing.Color = Emissive(tint, juice.standGlow, 1f);
            standOuterRing.Radius = juice.standOuterRadius;
            standOuterRing.Thickness = juice.standOuterThickness;
            standOuterRing.Color = Emissive(tint, juice.standGlow, 0.6f);
        }

        private void ApplyTeamColour() {
            m_Tint = Superficial35PaletteUtility.Get(teamColour);
            hologram.GetPropertyBlock(m_Block);
            if (icon != null)
                m_Block.SetTexture(s_IconId, icon.texture);
            hologram.SetPropertyBlock(m_Block);
        }

        private void ShowState(FlagVisualState newState, bool instant) {
            FlagVisualState previous = m_Shown;
            m_Shown = newState;
            m_Change?.Kill();
            m_NextBlip = Time.time + BlipInterval(newState);
            m_PingClock = 0f;

            if (newState == FlagVisualState.Respawning) {
                HideForRespawn();
                return;
            }
            visuals.localPosition = m_VisualsHome;
            m_Tint = Superficial35PaletteUtility.Get(teamColour);

            float size = SizeOf(newState);
            bool docked = newState == FlagVisualState.Docked;
            if (instant) {
                m_Size = size;
                m_StandFade = docked ? 1f : 0f;
                m_StandReach = 1f;
                m_PowerOn = 1f;
                m_Glitch = 0f;
                m_Flash = 0f;
                return;
            }

            FlagChangeJuice change = juice.For(previous, newState);
            float d = change.duration;
            // Coming back from hidden: grow from small so the bounce reads.
            if (previous is FlagVisualState.Respawning or FlagVisualState.Captured)
                m_Size = size * 0.4f;
            m_Glitch = change.glitch;
            m_Flash = change.flash;
            m_Change = DOTween.Sequence().SetLink(gameObject)
                .Join(DOTween.To(() => m_Size, v => m_Size = v, size, d).SetEase(Ease.OutBack, change.sizeBounce))
                .Join(DOTween.To(() => m_Glitch, v => m_Glitch = v, 0f, change.glitchTime).SetEase(Ease.InQuad))
                .Join(DOTween.To(() => m_Flash, v => m_Flash = v, 0f, d).SetEase(Ease.OutCubic));

            if (change.switchOn) {
                m_PowerOn = 0f;
                m_Change.Join(DOTween.To(() => m_PowerOn, v => m_PowerOn = v, 1f, d).SetEase(Ease.OutCubic));
            }

            switch (change.stand) {
                case FlagChangeJuice.StandMotion.SlamIn when docked:
                    m_StandReach = juice.standMotionReach;
                    m_StandFade = 0f;
                    m_Change.Join(DOTween.To(() => m_StandReach, v => m_StandReach = v, 1f, d).SetEase(Ease.OutBack, change.sizeBounce));
                    m_Change.Join(DOTween.To(() => m_StandFade, v => m_StandFade = v, 1f, d * 0.5f));
                    break;
                case FlagChangeJuice.StandMotion.BlowOut when !docked:
                    m_Change.Join(DOTween.To(() => m_StandReach, v => m_StandReach = v, juice.standMotionReach, d).SetEase(Ease.OutCubic));
                    m_Change.Join(DOTween.To(() => m_StandFade, v => m_StandFade = v, 0f, d).SetEase(Ease.InQuad));
                    break;
                default:
                    m_StandReach = 1f;
                    m_Change.Join(DOTween.To(() => m_StandFade, v => m_StandFade = v, docked ? 1f : 0f, d));
                    break;
            }

            if (change.burstRing)
                PlayBurst(m_Tint, 1f);
        }

        private void PlayBurst(Color tint, float scale) {
            m_BurstTween?.Kill();
            burst.enabled = true;
            burst.Radius = juice.burstStartRadius * scale;
            burst.Thickness = juice.burstThickness * scale;
            burst.Color = Emissive(tint, juice.burstGlow, 1f);
            m_BurstTween = DOTween.Sequence().SetLink(gameObject)
                .Join(DOTween.To(() => burst.Radius, v => burst.Radius = v, juice.burstEndRadius * scale, juice.burstDuration).SetEase(Ease.OutCubic))
                .Join(DOTween.To(() => burst.Thickness, v => burst.Thickness = v, 0f, juice.burstDuration).SetEase(Ease.InQuad))
                .OnComplete(HideBurst);
        }

        private void HideBurst() => burst.enabled = false;

        private void LateUpdate() {
            float time = Time.time;
            float dt = Time.deltaTime;

            if (juice.keepUpright)
                visuals.rotation = Quaternion.identity;
            visuals.localScale = new Vector3(m_Size, m_Size, 1f);

            UpdateBlip(time);
            UpdateStand(time, dt);
            UpdatePing(dt);
            UpdateResetTimer(time);
            UpdateHologram(time);
        }

        private void UpdateBlip(float time) {
            float interval = BlipInterval(m_Shown);
            if (interval > 0f && time >= m_NextBlip) {
                m_NextBlip = time + interval * Random.Range(0.7f, 1.3f);
                m_BlipStart = time;
            }
        }

        private float BlipGlitch(float time) {
            if (m_BlipStart < 0f || juice.blipDuration <= 0f)
                return 0f;

            float t = (time - m_BlipStart) / juice.blipDuration;
            if (t >= 1f) {
                m_BlipStart = -1f;
                return 0f;
            }
            // Quick rise, slower fall.
            return juice.blipStrength * (t < 0.3f ? t / 0.3f : 1f - (t - 0.3f) / 0.7f);
        }

        private void UpdateStand(float time, float dt) {
            bool show = m_StandFade > 0.001f;
            standRing.enabled = show;
            standOuterRing.enabled = show;
            if (!show)
                return;

            float breath = 1f - juice.standBreath * 0.5f * (1f + Mathf.Sin(time * 2f * Mathf.PI / Mathf.Max(0.05f, juice.standBreathTime)));
            float glow = juice.standGlow * breath;

            // The stand stays the same size in the world while the hologram above it grows and shrinks.
            float unscale = 1f / Mathf.Max(0.01f, m_Size);
            float reach = unscale * m_StandReach;
            standRing.Radius = juice.standRadius * reach;
            standRing.Thickness = juice.standThickness * unscale;
            standRing.Color = Emissive(m_Tint, glow, m_StandFade);

            m_StandAngle = Mathf.Repeat(m_StandAngle + juice.standSpin * 360f * dt, 360f);
            standOuterRing.transform.localRotation = Quaternion.Euler(0f, 0f, m_StandAngle);
            standOuterRing.Radius = juice.standOuterRadius * reach;
            standOuterRing.Thickness = juice.standOuterThickness * unscale;
            standOuterRing.Color = Emissive(m_Tint, glow, m_StandFade * 0.6f);
        }

        private void UpdatePing(float dt) {
            if (m_Shown != FlagVisualState.Dropped || juice.pingInterval <= 0f) {
                ping.enabled = false;
                return;
            }

            m_PingClock += dt;
            if (m_PingClock >= juice.pingInterval)
                m_PingClock -= juice.pingInterval;

            float t = m_PingClock / Mathf.Max(0.01f, juice.pingDuration);
            ping.enabled = t < 1f;
            if (t >= 1f)
                return;

            float unscale = 1f / Mathf.Max(0.01f, m_Size);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            ping.Radius = Mathf.Lerp(juice.pingStartRadius, juice.pingEndRadius, eased) * unscale;
            ping.Thickness = juice.pingThickness * (1f - t) * unscale;
            ping.Color = Emissive(m_Tint, juice.pingGlow, 1f - t);
        }

        private void UpdateResetTimer(float time) {
            bool show = m_Shown == FlagVisualState.Dropped && resetProgress >= 0f;
            resetTimer.enabled = show;
            resetTimerTrack.enabled = show;
            if (!show)
                return;

            float unscale = 1f / Mathf.Max(0.01f, m_Size);
            float radius = juice.timerRadius * unscale;
            float thickness = juice.timerThickness * unscale;

            // Speeds up from a slow pulse to fast flashing over the last part of the countdown.
            float alpha = 1f;
            if (resetProgress > juice.timerWarnFrom && juice.timerWarnFrom < 1f) {
                float urgency = (resetProgress - juice.timerWarnFrom) / (1f - juice.timerWarnFrom);
                float rate = Mathf.Lerp(1f, juice.timerWarnFlashRate, urgency);
                alpha = 0.55f + 0.45f * Mathf.Cos(time * rate * 2f * Mathf.PI);
            }

            // Drains clockwise from the top.
            float remaining = 1f - resetProgress;
            resetTimer.Radius = radius;
            resetTimer.Thickness = thickness;
            resetTimer.AngRadiansStart = 0.5f * Mathf.PI;
            resetTimer.AngRadiansEnd = 0.5f * Mathf.PI + remaining * 2f * Mathf.PI;
            resetTimer.Color = Emissive(m_Tint, juice.timerGlow, alpha);

            resetTimerTrack.Radius = radius;
            resetTimerTrack.Thickness = thickness;
            resetTimerTrack.Color = Emissive(m_Tint, juice.timerGlow, juice.timerTrackAlpha);
        }

        private void UpdateHologram(float time) {
            hologram.enabled = m_Shown != FlagVisualState.Respawning;
            float glow = m_Shown == FlagVisualState.Captured ? m_CaptureGlow : GlowOf(m_Shown);
            if (m_Shown == FlagVisualState.Dropped) {
                float blink = 0.5f * (1f + Mathf.Sin(time * 2f * Mathf.PI / Mathf.Max(0.05f, juice.droppedBlinkTime)));
                glow *= 1f - juice.droppedBlink * blink;
            }

            hologram.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_TintId, m_Tint);
            m_Block.SetFloat(s_EmissionId, glow);
            m_Block.SetFloat(s_PowerOnId, m_PowerOn);
            m_Block.SetFloat(s_GlitchId, Mathf.Max(m_Glitch, BlipGlitch(time)));
            m_Block.SetFloat(s_FlashId, m_Flash);
            m_Block.SetFloat(s_DimId, m_Shown == FlagVisualState.Carried ? juice.carriedFrameAlpha : 1f);
            m_Block.SetFloat(s_IconAlphaId, 1f);
            m_Block.SetFloat(s_RechargeAlphaId, 0f);
            m_Block.SetFloat(s_DashSpinId, FrameSpinOf(m_Shown));
            hologram.SetPropertyBlock(m_Block);
        }

        private float SizeOf(FlagVisualState s) => s switch {
            FlagVisualState.Carried => juice.carriedSize,
            FlagVisualState.Dropped => juice.droppedSize,
            _ => juice.dockedSize,
        };

        private float GlowOf(FlagVisualState s) => s switch {
            FlagVisualState.Carried => juice.carriedGlow,
            FlagVisualState.Dropped => juice.droppedGlow,
            _ => juice.dockedGlow,
        };

        private float FrameSpinOf(FlagVisualState s) => s switch {
            FlagVisualState.Carried => juice.carriedFrameSpin,
            FlagVisualState.Dropped => juice.droppedFrameSpin,
            _ => juice.dockedFrameSpin,
        };

        private float BlipInterval(FlagVisualState s) => s switch {
            FlagVisualState.Carried => juice.carriedBlipInterval,
            FlagVisualState.Dropped => juice.droppedBlipInterval,
            _ => juice.dockedBlipInterval,
        };

        private static Color Emissive(Color swatch, float glow, float alpha) =>
            new(swatch.r * glow, swatch.g * glow, swatch.b * glow, alpha);
    }
}
