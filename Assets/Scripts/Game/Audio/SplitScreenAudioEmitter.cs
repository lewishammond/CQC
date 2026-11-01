using System.Threading;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Audio
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class SplitScreenAudioEmitter : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float minDistance = 1f;
        [SerializeField, Min(0.01f)] private float maxDistance = 20f;
        [SerializeField, Min(0.01f)] private float stereoWidth = 10f;
        [SerializeField] private AnimationCurve attenuation = CreateNaturalFade();
        [Tooltip("How much duller the sound gets as it fades with distance (0 = never).")]
        [SerializeField, Range(0f, 1f)] private float muffleWithDistance = 0.7f;

        /// <summary>Cutoff of the distance low-pass at full muffle, when the sound has faded to nothing.</summary>
        private const float FarCutoffHz = 1200f;
        private const float OpenCutoffHz = 20000f;
        private const int MaxFilteredChannels = 8;

        private readonly float[] m_RolloffSamples = new float[SplitScreenAudioMixJob.RolloffSampleCount];
        private readonly float[] m_LowPassState = new float[MaxFilteredChannels];
        private AudioSource m_AudioSource;
        private float m_TargetLeftGain;
        private float m_TargetRightGain;
        private float m_CurrentLeftGain;
        private float m_CurrentRightGain;
        private bool m_Active;
        private float m_SampleRate = 48000f;
        private bool m_ResetFilter;

        /// <summary>
        /// The default distance fade: drops quickly close up and tails off gently, like a real sound
        /// (about -3 dB at 10% of the range, -7 dB at 25%, -14 dB at half way, silent at the end).
        /// A straight line instead keeps everything on screen almost equally loud, so nothing feels near or far.
        /// </summary>
        public static AnimationCurve CreateNaturalFade() => new(
            new Keyframe(0f, 1f, 0f, -3.6f),
            new Keyframe(0.1f, 0.7f, -2.4f, -2.4f),
            new Keyframe(0.25f, 0.45f, -1.4f, -1.4f),
            new Keyframe(0.5f, 0.2f, -0.7f, -0.7f),
            new Keyframe(0.75f, 0.07f, -0.35f, -0.35f),
            new Keyframe(1f, 0f, -0.2f, 0f));

        private void Awake()
        {
            EnsureAudioSource();
            BakeRolloff();
        }

        private void OnEnable()
        {
            EnsureAudioSource();
            ConfigureAudioSource();
            BakeRolloff();
            m_SampleRate = Mathf.Max(8000, AudioSettings.outputSampleRate);
            m_ResetFilter = true;
            Volatile.Write(ref m_Active, true);
            SplitScreenAudioSystem.RegisterEmitter(this);
        }

        private void OnDisable()
        {
            Volatile.Write(ref m_Active, false);
            SetTargetGains(float2.zero);
            SplitScreenAudioSystem.UnregisterEmitter(this);
        }

        private void OnValidate()
        {
            minDistance = Mathf.Max(0f, minDistance);
            maxDistance = Mathf.Max(minDistance + 0.01f, maxDistance);
            stereoWidth = Mathf.Max(0.01f, stereoWidth);
            attenuation ??= CreateNaturalFade();
            EnsureAudioSource();
            ConfigureAudioSource();
            BakeRolloff();
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            // Unity can keep calling the filter on a disabled component; a disabled emitter (e.g. a pooled voice
            // playing a heard-everywhere cue) must leave the sound untouched instead of applying zero gains.
            if (!Volatile.Read(ref m_Active))
                return;
            ProcessAudioBuffer(data, channels);
        }

        /// <summary>Applies per-cue spatial settings at runtime (used by pooled sound voices).</summary>
        public void Configure(float fullLoudnessDistance, float silentDistance, AnimationCurve fade, float muffle)
        {
            minDistance = Mathf.Max(0f, fullLoudnessDistance);
            maxDistance = Mathf.Max(minDistance + 0.01f, silentDistance);
            muffleWithDistance = Mathf.Clamp01(muffle);
            if (fade != null && fade != attenuation)
            {
                attenuation = fade;
                BakeRolloff();
            }
        }

        /// <summary>
        /// Jump straight to the gains for the current position (no fade from wherever this pooled
        /// voice last played) and clear the distance filter. Call just before the source starts.
        /// </summary>
        public void SnapToPosition()
        {
            var gains = SplitScreenAudioSystem.EvaluateNow(this);
            Volatile.Write(ref m_TargetLeftGain, gains.x);
            Volatile.Write(ref m_TargetRightGain, gains.y);
            m_CurrentLeftGain = gains.x;
            m_CurrentRightGain = gains.y;
            m_ResetFilter = true;
        }

        /// <summary>Loudness from the fade curve at a world distance (main thread).</summary>
        internal float EvaluateAttenuation(float distance)
        {
            if (distance >= maxDistance)
                return 0f;
            var normalized = Mathf.Clamp01((distance - minDistance) / Mathf.Max(maxDistance - minDistance, 0.001f));
            return Mathf.Clamp01(attenuation.Evaluate(normalized));
        }

        internal SplitScreenAudioEmitterData CreateSnapshot(int rolloffOffset)
        {
            var position = transform.position;
            return new SplitScreenAudioEmitterData
            {
                Position = new float2(position.x, position.y),
                MinDistance = minDistance,
                MaxDistance = maxDistance,
                StereoWidth = stereoWidth,
                RolloffOffset = rolloffOffset
            };
        }

        internal void CopyRolloffSamplesTo(Unity.Collections.NativeArray<float> destination, int destinationOffset)
        {
            for (var index = 0; index < m_RolloffSamples.Length; index++)
                destination[destinationOffset + index] = m_RolloffSamples[index];
        }

        internal void SetTargetGains(float2 gains)
        {
            Volatile.Write(ref m_TargetLeftGain, math.max(0f, gains.x));
            Volatile.Write(ref m_TargetRightGain, math.max(0f, gains.y));
        }

        internal void ProcessAudioBuffer(float[] data, int channels)
        {
            if (data == null || data.Length == 0 || channels <= 0)
                return;

            var frameCount = data.Length / channels;
            if (frameCount <= 0)
                return;

            var targetLeft = Volatile.Read(ref m_TargetLeftGain);
            var targetRight = Volatile.Read(ref m_TargetRightGain);
            var leftStep = (targetLeft - m_CurrentLeftGain) / frameCount;
            var rightStep = (targetRight - m_CurrentRightGain) / frameCount;

            // Far sounds lose their top end (air absorbs it), so distance reads as distance, not just "quieter".
            var filteredChannels = Mathf.Min(channels, MaxFilteredChannels);
            if (m_ResetFilter)
            {
                for (var channel = 0; channel < filteredChannels; channel++)
                    m_LowPassState[channel] = data[channel];
                m_ResetFilter = false;
            }

            var nearness = Mathf.Clamp01(Mathf.Sqrt(targetLeft * targetLeft + targetRight * targetRight));
            var muffle = muffleWithDistance * (1f - nearness);
            var filter = muffle > 0.01f;
            var coefficient = 1f;
            if (filter)
            {
                var cutoff = OpenCutoffHz * Mathf.Pow(FarCutoffHz / OpenCutoffHz, muffle);
                coefficient = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / m_SampleRate);
            }

            for (var frame = 0; frame < frameCount; frame++)
            {
                m_CurrentLeftGain += leftStep;
                m_CurrentRightGain += rightStep;
                var sampleIndex = frame * channels;

                // One-pole low-pass per channel. The state follows the dry signal while open, so turning it on never clicks.
                for (var channel = 0; channel < filteredChannels; channel++)
                {
                    var state = m_LowPassState[channel];
                    state += (data[sampleIndex + channel] - state) * coefficient;
                    m_LowPassState[channel] = state;
                    if (filter)
                        data[sampleIndex + channel] = state;
                }

                if (channels == 1)
                {
                    data[sampleIndex] *= (m_CurrentLeftGain + m_CurrentRightGain) * 0.5f;
                    continue;
                }

                data[sampleIndex] *= m_CurrentLeftGain;
                data[sampleIndex + 1] *= m_CurrentRightGain;
                var additionalChannelGain = (m_CurrentLeftGain + m_CurrentRightGain) * 0.5f;
                for (var channel = 2; channel < channels; channel++)
                    data[sampleIndex + channel] *= additionalChannelGain;
            }

            m_CurrentLeftGain = targetLeft;
            m_CurrentRightGain = targetRight;
        }

        private void EnsureAudioSource()
        {
            if (m_AudioSource == null)
                m_AudioSource = GetComponent<AudioSource>();
        }

        private void ConfigureAudioSource()
        {
            if (m_AudioSource == null)
                return;

            m_AudioSource.spatialBlend = 0f;
            m_AudioSource.dopplerLevel = 0f;
        }

        private void BakeRolloff()
        {
            for (var index = 0; index < m_RolloffSamples.Length; index++)
            {
                var normalizedDistance = index / (float)(m_RolloffSamples.Length - 1);
                m_RolloffSamples[index] = Mathf.Clamp01(attenuation.Evaluate(normalizedDistance));
            }
        }
    }
}
