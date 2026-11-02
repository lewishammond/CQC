using System;
using System.Collections.Generic;
using System.Threading;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Background;
using CQC.Game.Localization;
using CQC.Game.Splitscreen;
using CQC.Game.UI.Palette;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;

namespace CQC.Game.UI.MatchIntro
{
    /// <summary>One ship in the intro, with the presentation handles the sequence animates.</summary>
    public sealed class MatchIntroShip
    {
        public MatchIntroParticipant Info;
        /// <summary>Visual-only root, used to size the reticle; never the physics transform.</summary>
        public Transform VisualsRoot;
        /// <summary>The pilot's own view; null for ships without one (bots).</summary>
        public SplitscreenCamera Camera;
    }

    /// <summary>Everything the intro needs to play.</summary>
    public sealed class MatchIntroRequest
    {
        public IReadOnlyList<MatchIntroShip> Ships;
        public MatchIntroRule Rule;
        public string ModeName;
        /// <summary>The mode's description asset, so listeners (e.g. audio) can tell modes apart.</summary>
        public UnityEngine.Object ModeAsset;
        public string Objective;
        public Color ThemeColor;
        /// <summary>The mode's menu icon, shown on the mode card.</summary>
        public Sprite ModeIcon;
        /// <summary>HUD roots kept hidden until GO.</summary>
        public IReadOnlyList<GameObject> HudRoots;
        /// <summary>While this returns true the intro holds behind its closed shutter (e.g. loading still showing).</summary>
        public Func<bool> HoldBeforeReveal;
    }

    /// <summary>The moments of the match intro that listeners can react to.</summary>
    public enum MatchIntroBeat
    {
        CardSlam,
        TagLand,
        CountdownBeat,
        Go,
        /// <summary>The 3-2-1 begins; <see cref="MatchIntroSequence.CountdownSeconds"/> is how long until GO.</summary>
        CountdownStart,
    }

    /// <summary>
    /// Plays the match intro: reveal, ship reticles, mode card, the mode's special animation, countdown and GO. The same
    /// beats play for any number of players. Controls are the caller's job: it hands them over in <c>onGo</c>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class MatchIntroSequence : MonoBehaviour, IMatchIntroStage
    {
        [SerializeField, Tooltip("Timings and strengths. Empty uses the built-in defaults.")]
        private MatchIntroJuice juice;

        /// <summary>A beat of the intro landed, for feedback listeners (sound, haptics).</summary>
        public event Action<MatchIntroBeat> Beat;

        /// <summary>An intro starts playing. Static so listeners are subscribed before the first beat.</summary>
        public static event Action<MatchIntroSequence> Started;

        [Header("Events")]
        [SerializeField] private UnityEvent tagLanded = new();
        [SerializeField] private UnityEvent modeCardShown = new();
        [SerializeField] private UnityEvent<int> countdownBeat = new();
        [SerializeField] private UnityEvent go = new();

        private sealed class CameraFx
        {
            public SplitscreenCamera Camera;
            public float Zoom = 1f;

            public void Apply() => Camera.SetPresentationLens(Zoom, 0f);
        }

        private readonly List<CameraFx> m_Cameras = new();
        private readonly List<MatchIntroParticipant> m_Participants = new();
        private readonly List<CanvasGroup> m_HudGroups = new();
        private MatchIntroJuice m_Juice;
        private MatchIntroOverlay m_Overlay;
        private ShipIntroTagDrawer m_TagDrawer;
        private MatchIntroRequest m_Request;
        private bool m_OwnsJuice;
        private float m_Clock;
        private readonly List<SpaceBackground> m_Backgrounds = new();
        private float m_ArenaDim;

        public bool IsPlaying { get; private set; }

        /// <summary>The mode being introduced (its description asset), or null.</summary>
        public UnityEngine.Object ModeAsset => m_Request?.ModeAsset;

        /// <summary>Seconds from the countdown starting to GO. Valid from <see cref="MatchIntroBeat.CountdownStart"/>.</summary>
        public float CountdownSeconds { get; private set; }

        public MatchIntroJuice Juice
        {
            get => juice;
            set => juice = value;
        }

        public UnityEvent TagLanded => tagLanded;
        public UnityEvent ModeCardShown => modeCardShown;
        public UnityEvent<int> CountdownBeat => countdownBeat;
        public UnityEvent Go => go;

        IReadOnlyList<MatchIntroParticipant> IMatchIntroStage.Participants => m_Participants;
        RectTransform IMatchIntroStage.OverlayRoot => m_Overlay != null ? m_Overlay.Root : null;
        string IMatchIntroStage.ModeName => m_Request?.ModeName;
        string IMatchIntroStage.Objective => m_Request?.Objective;
        Color IMatchIntroStage.ThemeColor => m_Request?.ThemeColor ?? Superficial35Palette.Primary;

        /// <summary>
        /// Plays the whole intro on one beat grid. <paramref name="onGo"/> runs on the GO beat, the instant play should
        /// begin; the GO flourish then finishes before this returns.
        /// </summary>
        public async Awaitable PlayAsync(MatchIntroRequest request, Action onGo, CancellationToken cancellationToken)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            IsPlaying = true;
            Started?.Invoke(this);
            m_Request = request;
            var rule = request.Rule ?? new MatchIntroRule();
            bool completed = false;
            try
            {
                Setup(request);
                var j = m_Juice;
                float quarter = j.beat * 0.25f;

                foreach (var fx in m_Cameras)
                {
                    fx.Zoom = j.revealZoom;
                    fx.Apply();
                }
                if (j.arenaWakeUp)
                    SetArenaDim(j.arenaIntroDim);
                if (request.HoldBeforeReveal != null)
                {
                    while (request.HoldBeforeReveal())
                        await Awaitable.NextFrameAsync(cancellationToken);
                }

                // Reveal: the menus' wipe sweeps off while every camera settles in, together.
                m_Clock = Time.unscaledTime;
                m_Overlay.Reveal();
                foreach (var fx in m_Cameras)
                {
                    DOTween.To(() => fx.Zoom, v => fx.Zoom = v, 1f, j.revealSettle)
                        .SetEase(Ease.OutCubic).SetId(this).SetUpdate(true);
                }

                // Roll call: reticles lock on one quarter-beat apart.
                float next = MatchIntroTiming.OnGrid(j.revealWipe * 0.5f, j.beat);
                if (rule.ShowShipTags && request.Ships.Count > 0)
                    next = MatchIntroTiming.OnGrid(LockReticles(request.Ships, next) + j.partIn + j.cardDelayBeats * j.beat, j.beat);
                else
                    next = MatchIntroTiming.OnGrid(j.revealSettle * 0.5f, j.beat);

                if (rule.ShowModeCard)
                {
                    await WaitUntilAsync(next, cancellationToken);
                    m_TagDrawer.SetPresence(j.ringsBehindCard, j.partIn);
                    float card = m_Overlay.PlayModeCard(request.ModeName, request.Objective, request.ModeIcon, () =>
                        {
                            Beat?.Invoke(MatchIntroBeat.CardSlam);
                            modeCardShown.Invoke();
                        });
                    next = MatchIntroTiming.OnGrid(next + card, j.beat);
                }

                if (rule.SpecialAnimation != null)
                {
                    await WaitUntilAsync(next, cancellationToken);
                    await rule.SpecialAnimation.PlayAsync(this, cancellationToken);
                    next = MatchIntroTiming.OnGrid(Elapsed, j.beat);
                }

                await WaitUntilAsync(next, cancellationToken);
                m_Overlay.ShowCountdown();
                CountdownSeconds = quarter * 2f + rule.CountdownBeats * j.beat * j.beatsPerCount;
                Beat?.Invoke(MatchIntroBeat.CountdownStart);
                m_TagDrawer.SetPresence(1f, j.partIn);
                next += quarter * 2f;

                int counts = rule.CountdownBeats;
                for (int count = counts; count >= 1; count--)
                {
                    await WaitUntilAsync(next, cancellationToken);
                    m_Overlay.PlayBeat(count);
                    Beat?.Invoke(MatchIntroBeat.CountdownBeat);
                    countdownBeat.Invoke(count);
                    next += j.beat * j.beatsPerCount;
                }

                // GO: play begins on this exact beat; the flourish runs on afterwards.
                await WaitUntilAsync(next, cancellationToken);
                onGo?.Invoke();
                Beat?.Invoke(MatchIntroBeat.Go);
                go.Invoke();
                float goLength = Mathf.Max(m_Overlay.PlayGo(TextTables.Ui("Intro.Go")), m_TagDrawer.Burst());
                if (j.arenaWakeUp)
                    goLength = Mathf.Max(goLength, WakeArena());
                foreach (var group in m_HudGroups)
                {
                    if (group != null)
                        group.DOFade(1f, j.hudFade).SetEase(Ease.OutCubic).SetId(this).SetUpdate(true);
                }
                await WaitUntilAsync(next + Mathf.Max(goLength, j.hudFade), cancellationToken);
                completed = true;
            }
            finally
            {
                Teardown(completed);
                IsPlaying = false;
            }
        }

        private float Elapsed => Time.unscaledTime - m_Clock;

        private void SetArenaDim(float extra)
        {
            m_ArenaDim = extra;
            foreach (var background in m_Backgrounds)
            {
                if (background != null)
                    background.SetPresentationDimming(extra);
            }
        }

        // GO: the sky powers on, flickering like lights coming up, then settles at its normal brightness.
        private float WakeArena()
        {
            var j = m_Juice;
            var seq = DOTween.Sequence().SetId(this).SetUpdate(true);
            if (j.arenaWakeFlicker)
            {
                seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, 0f, 0.04f));
                seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, j.arenaIntroDim * 0.6f, 0.05f));
                seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, 0f, 0.04f));
                seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, j.arenaIntroDim * 0.3f, 0.05f));
            }
            seq.Append(DOTween.To(() => m_ArenaDim, SetArenaDim, 0f, j.arenaWakeSettle).SetEase(Ease.OutCubic));
            return seq.Duration();
        }

        private void Setup(MatchIntroRequest request)
        {
            m_Juice = juice;
            if (m_Juice == null)
            {
                m_Juice = ScriptableObject.CreateInstance<MatchIntroJuice>();
                m_OwnsJuice = true;
            }

            m_Participants.Clear();
            m_Cameras.Clear();
            foreach (var ship in request.Ships)
            {
                m_Participants.Add(ship.Info);
                if (ship.Camera != null)
                    m_Cameras.Add(new CameraFx { Camera = ship.Camera });
            }

            m_Backgrounds.Clear();
            m_Backgrounds.AddRange(FindObjectsByType<SpaceBackground>(FindObjectsInactive.Exclude));

            m_HudGroups.Clear();
            if (request.HudRoots != null)
            {
                foreach (var hud in request.HudRoots)
                {
                    if (hud == null)
                        continue;
                    if (!hud.TryGetComponent(out CanvasGroup group))
                        group = hud.AddComponent<CanvasGroup>();
                    group.alpha = 0f;
                    m_HudGroups.Add(group);
                }
            }

            var overlayObject = new GameObject("Match Intro Overlay", typeof(RectTransform));
            overlayObject.transform.SetParent(transform, false);
            m_Overlay = overlayObject.AddComponent<MatchIntroOverlay>();
            m_Overlay.Build(m_Juice);
            m_Overlay.SetTheme(request.ThemeColor);

            var drawerObject = new GameObject("Match Intro Reticles");
            drawerObject.transform.SetParent(transform, false);
            m_TagDrawer = drawerObject.AddComponent<ShipIntroTagDrawer>();
            m_TagDrawer.Configure(m_Juice);
        }

        // Returns the clock time the last reticle locks.
        private float LockReticles(IReadOnlyList<MatchIntroShip> ships, float firstAt)
        {
            var j = m_Juice;
            float quarter = j.beat * 0.25f;
            float lastLock = firstAt;
            for (int i = 0; i < ships.Count; i++)
            {
                var ship = ships[i];
                if (ship.Info.Ship == null)
                    continue;

                float at = firstAt + i * j.reticleStaggerQuarters * quarter;
                float locked = m_TagDrawer.Lock(ship.Info.Ship, ship.Info.Label, ship.Info.Callsign, ship.Info.Color,
                    VisualRadius(ship.VisualsRoot != null ? ship.VisualsRoot : ship.Info.Ship), at - Elapsed, () =>
                    {
                        Beat?.Invoke(MatchIntroBeat.TagLand);
                        tagLanded.Invoke();
                    });
                lastLock = Mathf.Max(lastLock, Elapsed + locked);
            }
            return lastLock;
        }

        private static float VisualRadius(Transform root)
        {
            // Hull only: particles, trails and VFX would balloon the bounds.
            var renderers = root.GetComponentsInChildren<Renderer>();
            bool found = false;
            var bounds = default(Bounds);
            foreach (var renderer in renderers)
            {
                if (renderer is not (SpriteRenderer or MeshRenderer))
                    continue;
                if (found)
                    bounds.Encapsulate(renderer.bounds);
                else
                    bounds = renderer.bounds;
                found = true;
            }
            return found ? Mathf.Max(bounds.extents.x, bounds.extents.y) : 1f;
        }

        private void LateUpdate()
        {
            if (!IsPlaying)
                return;
            foreach (var fx in m_Cameras)
            {
                if (fx.Camera != null)
                    fx.Apply();
            }
        }

        // Waits until the intro clock reaches the given time, so every beat lands on the grid.
        private async Awaitable WaitUntilAsync(float clockTime, CancellationToken cancellationToken)
        {
            while (Elapsed < clockTime)
                await Awaitable.NextFrameAsync(cancellationToken);
        }

        private void Teardown(bool completed)
        {
            // Complete rather than drop, so punched ships and faded HUDs land on their resting values.
            DOTween.Kill(this, true);
            SetArenaDim(0f);
            m_Backgrounds.Clear();
            foreach (var fx in m_Cameras)
            {
                if (fx.Camera != null)
                    fx.Camera.SetPresentationLens(1f, 0f);
            }
            foreach (var group in m_HudGroups)
            {
                if (group != null)
                    group.alpha = 1f;
            }
            if (m_Overlay != null)
                Destroy(m_Overlay.gameObject);
            // After a full run the names are still lingering on the ships; let them finish on their own.
            if (m_TagDrawer != null)
            {
                if (completed)
                    m_TagDrawer.DestroyWhenDone();
                else
                    Destroy(m_TagDrawer.gameObject);
            }
            if (m_OwnsJuice && m_Juice != null)
                Destroy(m_Juice);

            m_OwnsJuice = false;
            m_Overlay = null;
            m_TagDrawer = null;
            m_Cameras.Clear();
            m_HudGroups.Clear();
        }
    }
}
