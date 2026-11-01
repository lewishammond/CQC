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
        [SerializeField] private AnimationCurve attenuation = AnimationCurve.Linear(0f, 1f, 1f, 0f);

        private readonly float[] m_RolloffSamples = new float[SplitScreenAudioMixJob.RolloffSampleCount];
        private AudioSource m_AudioSource;
        private float m_TargetLeftGain;
        private float m_TargetRightGain;
        private float m_CurrentLeftGain;
        private float m_CurrentRightGain;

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
            SplitScreenAudioSystem.RegisterEmitter(this);
        }

        private void OnDisable()
        {
            SetTargetGains(float2.zero);
            SplitScreenAudioSystem.UnregisterEmitter(this);
        }

        private void OnValidate()
        {
            minDistance = Mathf.Max(0f, minDistance);
            maxDistance = Mathf.Max(minDistance + 0.01f, maxDistance);
            stereoWidth = Mathf.Max(0.01f, stereoWidth);
            if (attenuation == null)
                attenuation = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            EnsureAudioSource();
            ConfigureAudioSource();
            BakeRolloff();
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            ProcessAudioBuffer(data, channels);
        }

        /// <summary>Applies per-cue spatial settings at runtime (used by pooled sound voices).</summary>
        public void Configure(float fullLoudnessDistance, float silentDistance, float width, AnimationCurve fade)
        {
            minDistance = Mathf.Max(0f, fullLoudnessDistance);
            maxDistance = Mathf.Max(minDistance + 0.01f, silentDistance);
            stereoWidth = Mathf.Max(0.01f, width);
            if (fade != null && fade != attenuation)
            {
                attenuation = fade;
                BakeRolloff();
            }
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

            for (var frame = 0; frame < frameCount; frame++)
            {
                m_CurrentLeftGain += leftStep;
                m_CurrentRightGain += rightStep;
                var sampleIndex = frame * channels;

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
