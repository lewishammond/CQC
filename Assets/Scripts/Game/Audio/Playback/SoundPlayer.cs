using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Audio
{
    /// <summary>
    /// Plays <see cref="SoundCue"/>s through a fixed pool of split-screen emitter voices.
    /// Created by <see cref="AudioBootstrap"/>. Hooks reach it through <see cref="Sound.Player"/>.
    /// </summary>
    [AutoStaticsCleanup]
    [DisallowMultipleComponent]
    public sealed partial class SoundPlayer : MonoBehaviour, ISoundPlayer
    {
        /// <summary>One entry in the recent-plays history shown by the Sound Monitor.</summary>
        public struct PlayRecord
        {
            public SoundCue Cue;
            public Object PlayedBy;
            public float Time;
            public Vector2 Position;
            public DropReason Reason;
            public bool Dropped => Reason != DropReason.None;
        }

        /// <summary>Why a play was dropped; <see cref="DropReason.None"/> when it played.</summary>
        public enum DropReason
        {
            None,
            NoClips,
            NotLoaded,
            TooSoon,
            OutOfVoices,
        }

        public const int HistoryLength = 128;

        /// <summary>How long a copy cut by its cue's cap takes to fade out. Long enough not to click, short enough to read as a cut.</summary>
        private const float CutFadeSeconds = 0.04f;

        [Tooltip("Total sounds that can play at once across every screen.")]
        [SerializeField, Range(8, 128)] private int voiceCount = 48;

        private SoundVoice[] m_Voices;
        private readonly Dictionary<SoundCue, float> m_LastPlayed = new();
        private readonly PlayRecord[] m_History = new PlayRecord[HistoryLength];
        private int m_HistoryNext;
        private int m_HistoryCount;
        private readonly HashSet<SoundCue> m_Muted = new();
        private readonly HashSet<SoundCue> m_WarnedNotLoaded = new();
        private SoundCue m_Solo;

        public static SoundPlayer Current { get; private set; }

        /// <summary>Every pooled voice; check <see cref="SoundVoice.IsPlaying"/>.</summary>
        public IReadOnlyList<SoundVoice> Voices => m_Voices;
        public int HistoryCount => m_HistoryCount;

        /// <summary>Most recent first.</summary>
        public PlayRecord GetHistory(int newestIndex) =>
            m_History[(m_HistoryNext - 1 - newestIndex + HistoryLength * 2) % HistoryLength];

        public void ClearHistory() => m_HistoryCount = m_HistoryNext = 0;

        /// <summary>Debug: silence a cue (or everything except the solo cue) to find what you're hearing.</summary>
        public bool IsMuted(SoundCue cue) => m_Muted.Contains(cue) || (m_Solo != null && m_Solo != cue);
        public bool IsMutedByUser(SoundCue cue) => m_Muted.Contains(cue);
        public void SetMuted(SoundCue cue, bool muted) { if (muted) m_Muted.Add(cue); else m_Muted.Remove(cue); }
        public SoundCue Solo { get => m_Solo; set => m_Solo = value; }

        private void Awake()
        {
            m_Voices = new SoundVoice[voiceCount];
            for (var index = 0; index < voiceCount; index++)
            {
                var go = new GameObject($"Voice {index}", typeof(AudioSource), typeof(SplitScreenAudioEmitter), typeof(SoundVoice));
                go.transform.SetParent(transform, false);
                var voice = go.GetComponent<SoundVoice>();
                voice.Init();
                m_Voices[index] = voice;
            }
        }

        private void OnEnable()
        {
            Current = this;
            Sound.Register(this);
        }

        private void OnDisable()
        {
            if (Current == this)
                Current = null;
            Sound.Unregister(this);
            if (m_Voices == null)
                return;
            foreach (var voice in m_Voices)
                voice.Halt();
        }

        private void Update()
        {
            var deltaTime = Time.unscaledDeltaTime;
            foreach (var voice in m_Voices)
            {
                voice.Tick(deltaTime);
                if (voice.IsBusy)
                    voice.SetMutedForDebug(IsMuted(voice.Cue));
            }
        }

        public void Play(SoundCue cue, Vector2 position, Object source, float loudnessScale = 1f, float pitchScale = 1f)
        {
            var voice = Claim(cue, source, position);
            if (voice != null)
                voice.Begin(cue, position, null, source, false, cue.PickLoudness(loudnessScale), cue.PickPitch(pitchScale), 0f);
        }

        public SoundLoop PlayTracked(SoundCue cue, Vector2 position, Object source, float loudnessScale = 1f, float pitchScale = 1f)
        {
            var voice = Claim(cue, source, position);
            if (voice == null)
                return default;
            var generation = voice.Begin(cue, position, null, source, false, cue.PickLoudness(loudnessScale), cue.PickPitch(pitchScale), 0f);
            return new SoundLoop(voice, generation);
        }

        public void Play(SoundCue cue, Transform follow, Object source, float loudnessScale = 1f, float pitchScale = 1f)
        {
            if (follow == null)
                return;
            var voice = Claim(cue, source, follow.position);
            if (voice != null)
                voice.Begin(cue, follow.position, follow, source, false, cue.PickLoudness(loudnessScale), cue.PickPitch(pitchScale), 0f);
        }

        public SoundLoop StartLoop(SoundCue cue, Transform follow, Object source, float input01 = 0f)
        {
            if (follow == null)
                return default;
            var voice = Claim(cue, source, follow.position, ignoreGap: true);
            if (voice == null)
                return default;
            var generation = voice.Begin(cue, follow.position, follow, source, true, 0f, 0f, input01);
            return new SoundLoop(voice, generation);
        }

        /// <summary>
        /// Finds a voice for the cue, or null if it should be dropped. Order: respect the cue's
        /// gap, cut its oldest copy when at its cap, take a free voice, else steal the least
        /// important (oldest on ties) voice that is not more important than this cue.
        /// </summary>
        private SoundVoice Claim(SoundCue cue, Object source, Vector2 position, bool ignoreGap = false)
        {
            if (cue == null || m_Voices == null)
                return null;

            var now = Time.unscaledTime;
            var drop = !cue.HasClips ? DropReason.NoClips
                : !cue.IsLoaded ? DropReason.NotLoaded
                : !cue.HasLoadedClips ? DropReason.NoClips
                : !ignoreGap && cue.MinGap > 0f && m_LastPlayed.TryGetValue(cue, out var last) && now - last < cue.MinGap ? DropReason.TooSoon
                : DropReason.None;
            if (drop != DropReason.None)
            {
                if (drop == DropReason.NotLoaded)
                    WarnNotLoaded(cue, source);
                Record(cue, source, position, now, drop);
                return null;
            }

            SoundVoice free = null, fading = null, oldestSame = null, weakest = null;
            var sameCount = 0;
            foreach (var voice in m_Voices)
            {
                if (!voice.IsBusy)
                {
                    free ??= voice;
                    continue;
                }

                // Already being cut: nearly silent, so it is the cheapest voice to reuse.
                if (voice.IsFading)
                {
                    if (fading == null || voice.StartedAt < fading.StartedAt)
                        fading = voice;
                    continue;
                }

                if (voice.Cue == cue)
                {
                    sameCount++;
                    if (oldestSame == null || voice.StartedAt < oldestSame.StartedAt)
                        oldestSame = voice;
                }

                if (weakest == null || voice.Importance < weakest.Importance ||
                    (voice.Importance == weakest.Importance && voice.StartedAt < weakest.StartedAt))
                    weakest = voice;
            }

            // Stopping a voice mid-waveform clicks, so a copy over the cap fades out on its own voice
            // while the new one starts elsewhere. Only reuse it outright when nothing else is spare.
            SoundVoice chosen;
            if (sameCount >= cue.MaxAtOnce)
            {
                var spare = free ?? fading;
                if (spare != null)
                    oldestSame.FadeOut(CutFadeSeconds);
                chosen = spare ?? oldestSame;
            }
            else if (free != null)
                chosen = free;
            else if (fading != null)
                chosen = fading;
            else if (weakest != null && weakest.Importance <= cue.Importance)
                chosen = weakest;
            else
                chosen = null;

            Record(cue, source, position, now, chosen == null ? DropReason.OutOfVoices : DropReason.None);
            if (chosen != null)
                m_LastPlayed[cue] = now;
            return chosen;
        }

        // A cue played before SoundLibrary finished, or one that isn't Addressable so it never gets loaded.
        private void WarnNotLoaded(SoundCue cue, Object source)
        {
            if (!SoundLibrary.IsLoaded || !m_WarnedNotLoaded.Add(cue))
                return;
            Debug.LogWarning($"[Sound] '{cue.name}' (played by {(source != null ? source.name : "?")}) isn't loaded. " +
                             "Make the cue Addressable so it loads at startup.", cue);
        }

        private void Record(SoundCue cue, Object source, Vector2 position, float time, DropReason dropped)
        {
            m_History[m_HistoryNext] = new PlayRecord { Cue = cue, PlayedBy = source, Time = time, Position = position, Reason = dropped };
            m_HistoryNext = (m_HistoryNext + 1) % HistoryLength;
            if (m_HistoryCount < HistoryLength)
                m_HistoryCount++;
        }
    }

    /// <summary>Static access point for hooks. Null-safe: plays nothing when no player is loaded.</summary>
    [AutoStaticsCleanup]
    public static partial class Sound
    {
        private static ISoundPlayer s_Player;

        public static ISoundPlayer Player => s_Player ?? NullSoundPlayer.Instance;

        internal static void Register(ISoundPlayer player) => s_Player = player;

        internal static void Unregister(ISoundPlayer player)
        {
            if (s_Player == player)
                s_Player = null;
        }
    }

    internal sealed class NullSoundPlayer : ISoundPlayer
    {
        [NoAutoStaticsCleanup] internal static readonly NullSoundPlayer Instance = new();
        public void Play(SoundCue cue, Vector2 position, Object source, float loudnessScale = 1f, float pitchScale = 1f) { }
        public void Play(SoundCue cue, Transform follow, Object source, float loudnessScale = 1f, float pitchScale = 1f) { }
        public SoundLoop PlayTracked(SoundCue cue, Vector2 position, Object source, float loudnessScale = 1f, float pitchScale = 1f) => default;
        public SoundLoop StartLoop(SoundCue cue, Transform follow, Object source, float input01 = 0f) => default;
    }
}
