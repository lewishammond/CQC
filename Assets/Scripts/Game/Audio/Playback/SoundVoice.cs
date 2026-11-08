using UnityEngine;

namespace CQC.Game.Audio
{
    /// <summary>
    /// One pooled AudioSource + <see cref="SplitScreenAudioEmitter"/>. Owned and ticked by
    /// <see cref="SoundPlayer"/>; hooks only ever hold a <see cref="SoundLoop"/>.
    /// </summary>
    [AddComponentMenu("")]
    [RequireComponent(typeof(AudioSource), typeof(SplitScreenAudioEmitter))]
    public sealed class SoundVoice : MonoBehaviour
    {
        // ---- Read-only view for the Sound Monitor ----
        public SoundCue PlayingCue => Cue;
        public Object PlayedBy { get; private set; }
        public bool IsPlaying => IsBusy;
        public bool IsLooping => m_IsLoop;
        public float LoopInput => m_LoopCurrent;
        public float CurrentLoudness => m_Source != null ? m_Source.volume : 0f;
        public string ClipName => m_Source != null && m_Source.resource != null ? m_Source.resource.name : "";

        private AudioSource m_Source;
        private SplitScreenAudioEmitter m_Emitter;
        private Transform m_Follow;
        private bool m_Following;
        private bool m_IsLoop;
        private float m_LoopTarget;
        private float m_LoopCurrent;
        private float m_FadeRate;
        private float m_FadeGain = 1f;
        private float m_Loudness;

        internal SoundCue Cue { get; private set; }
        /// <summary>Being cut: on its way out, doesn't count towards its cue's cap and is first to be reused.</summary>
        internal bool IsFading => m_FadeRate > 0f;
        internal int Generation { get; private set; }
        internal bool IsBusy { get; private set; }
        internal float StartedAt { get; private set; }
        internal int Importance => Cue != null ? Cue.Importance : 0;

        internal void Init()
        {
            m_Source = GetComponent<AudioSource>();
            m_Emitter = GetComponent<SplitScreenAudioEmitter>();
            m_Source.playOnAwake = false;
            m_Source.loop = false;
            m_Emitter.enabled = false;
        }

        internal int Begin(SoundCue cue, Vector2 position, Transform follow, Object source, bool loop,
            float loudness, float pitch, float input01)
        {
            Halt();
            Generation++;
            Cue = cue;
            PlayedBy = source;
            IsBusy = true;
            StartedAt = Time.unscaledTime;
            m_Follow = follow;
            m_Following = follow != null;
            m_IsLoop = loop;
            m_LoopTarget = m_LoopCurrent = input01;
            m_FadeRate = 0f;
            m_FadeGain = 1f;
            m_Loudness = loudness;

            transform.position = m_Following ? follow.position : (Vector3)position;
            m_Emitter.Configure(cue.FullLoudnessDistance, cue.SilentDistance, cue.FadeWithDistance, cue.MuffleWithDistance);
            m_Emitter.enabled = !cue.HeardEverywhere;

            m_Source.resource = cue.PickClip();
            m_Source.outputAudioMixerGroup = cue.MixerGroup;
            m_Source.ignoreListenerPause = cue.PlaysWhilePaused;
            if (cue.MixerGroup != null)
                AudioVolumes.Register(cue.MixerGroup.audioMixer);
            m_Source.loop = loop;
            m_Source.volume = loop ? cue.LoopLoudness(input01) : loudness;
            m_Source.pitch = loop ? cue.LoopPitch(input01) : pitch;

            if (m_Emitter.enabled)
                m_Emitter.SnapToPosition();
            m_Source.Play();
            return Generation;
        }

        internal void SetMutedForDebug(bool muted)
        {
            if (m_Source.mute != muted)
                m_Source.mute = muted;
        }

        internal void SetLoopInput(float input01) => m_LoopTarget = Mathf.Clamp01(input01);

        internal void FadeOut(float seconds)
        {
            if (seconds <= 0f)
            {
                Halt();
                return;
            }

            m_FadeRate = 1f / seconds;
        }

        /// <summary>Called once per frame by the player. Returns false when the voice is free again.</summary>
        internal bool Tick(float deltaTime)
        {
            if (!IsBusy)
                return false;

            if (m_Following)
            {
                // The followed object was destroyed: let one-shots finish in place, end loops.
                if (m_Follow == null)
                {
                    m_Following = false;
                    if (m_IsLoop)
                        FadeOut(0.1f);
                }
                else
                {
                    transform.position = m_Follow.position;
                }
            }

            if (m_FadeRate > 0f)
            {
                m_FadeGain -= m_FadeRate * deltaTime;
                if (m_FadeGain <= 0f)
                {
                    Halt();
                    return false;
                }
            }

            if (m_IsLoop)
            {
                var t = 1f - Mathf.Exp(-Cue.Responsiveness * deltaTime);
                m_LoopCurrent += (m_LoopTarget - m_LoopCurrent) * t;
                m_Source.volume = Cue.LoopLoudness(m_LoopCurrent) * m_FadeGain;
                m_Source.pitch = Cue.LoopPitch(m_LoopCurrent);
                return true;
            }

            // Cue's Max Length: start the fade so it reaches silence right at Max Length.
            var maxLength = Cue.MaxLength;
            if (maxLength > 0f && m_FadeRate <= 0f &&
                Time.unscaledTime - StartedAt >= maxLength - Mathf.Min(Cue.FadeOutTime, maxLength))
                FadeOut(Mathf.Min(Cue.FadeOutTime, maxLength));

            if (m_FadeRate > 0f)
                m_Source.volume = m_Loudness * m_FadeGain;

            if (!IsBusy || !m_Source.isPlaying)
            {
                Halt();
                return false;
            }

            return true;
        }

        internal void Halt()
        {
            if (!IsBusy)
                return;

            IsBusy = false;
            Cue = null;
            PlayedBy = null;
            m_Follow = null;
            m_Following = false;
            // Only stop: clearing the resource and deactivating the voice left reused voices playing silently.
            m_Source.Stop();
            m_Emitter.enabled = false;
        }
    }
}
