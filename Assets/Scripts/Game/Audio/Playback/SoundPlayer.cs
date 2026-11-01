using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Audio
{
    /// <summary>
    /// Plays <see cref="SoundCue"/>s through a fixed pool of split-screen emitter voices.
    /// Place one next to the <see cref="SplitScreenAudioSystem"/>. Hooks reach it through
    /// <see cref="Sound.Player"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SoundPlayer : MonoBehaviour, ISoundPlayer
    {
        [Tooltip("Total sounds that can play at once across every screen.")]
        [SerializeField, Range(8, 128)] private int voiceCount = 48;

        private SoundVoice[] m_Voices;
        private readonly Dictionary<SoundCue, float> m_LastPlayed = new();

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

        private void OnEnable() => Sound.Register(this);

        private void OnDisable()
        {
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
                voice.Tick(deltaTime);
        }

        public void Play(SoundCue cue, Vector2 position, float loudnessScale = 1f, float pitchScale = 1f)
        {
            var voice = Claim(cue);
            if (voice != null)
                voice.Begin(cue, position, null, false, cue.PickLoudness(loudnessScale), cue.PickPitch(pitchScale), 0f);
        }

        public void Play(SoundCue cue, Transform follow, float loudnessScale = 1f, float pitchScale = 1f)
        {
            if (follow == null)
                return;
            var voice = Claim(cue);
            if (voice != null)
                voice.Begin(cue, follow.position, follow, false, cue.PickLoudness(loudnessScale), cue.PickPitch(pitchScale), 0f);
        }

        public SoundLoop StartLoop(SoundCue cue, Transform follow, float input01 = 0f)
        {
            if (follow == null)
                return default;
            var voice = Claim(cue, ignoreGap: true);
            if (voice == null)
                return default;
            var generation = voice.Begin(cue, follow.position, follow, true, 0f, 0f, input01);
            return new SoundLoop(voice, generation);
        }

        /// <summary>
        /// Finds a voice for the cue, or null if it should be dropped. Order: respect the cue's
        /// gap, cut its oldest copy when at its cap, take a free voice, else steal the least
        /// important (oldest on ties) voice that is not more important than this cue.
        /// </summary>
        private SoundVoice Claim(SoundCue cue, bool ignoreGap = false)
        {
            if (cue == null || !cue.HasClips || m_Voices == null)
                return null;

            var now = Time.unscaledTime;
            if (!ignoreGap && cue.MinGap > 0f && m_LastPlayed.TryGetValue(cue, out var last) && now - last < cue.MinGap)
                return null;

            SoundVoice free = null, oldestSame = null, weakest = null;
            var sameCount = 0;
            foreach (var voice in m_Voices)
            {
                if (!voice.IsBusy)
                {
                    free ??= voice;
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

            SoundVoice chosen;
            if (sameCount >= cue.MaxAtOnce)
                chosen = oldestSame;
            else if (free != null)
                chosen = free;
            else if (weakest != null && weakest.Importance <= cue.Importance)
                chosen = weakest;
            else
                return null;

            m_LastPlayed[cue] = now;
            return chosen;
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
        public void Play(SoundCue cue, Vector2 position, float loudnessScale = 1f, float pitchScale = 1f) { }
        public void Play(SoundCue cue, Transform follow, float loudnessScale = 1f, float pitchScale = 1f) { }
        public SoundLoop StartLoop(SoundCue cue, Transform follow, float input01 = 0f) => default;
    }
}
