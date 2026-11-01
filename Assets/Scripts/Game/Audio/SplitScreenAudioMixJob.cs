using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace CQC.Game.Audio
{
    [BurstCompile(OptimizeFor = OptimizeFor.Performance, FloatMode = FloatMode.Fast, FloatPrecision = FloatPrecision.Low)]
    internal struct SplitScreenAudioMixJob : IJobParallelFor
    {
        public const int RolloffSampleCount = 64;

        /// <summary>
        /// How far toward one speaker a sound can pan (1 = fully into one ear). Below 1 the far ear
        /// still hears a little of it (about -16 dB at the edge), which sounds like a place in the
        /// room rather than a sound stuck to one headphone.
        /// </summary>
        public const float MaxPan = 0.8f;

        [ReadOnly] public NativeArray<SplitScreenAudioListenerData> Listeners;
        public int ListenerCount;
        [ReadOnly] public NativeArray<SplitScreenAudioEmitterData> Emitters;
        [ReadOnly] public NativeArray<float> RolloffSamples;
        [WriteOnly] public NativeArray<float2> OutputGains;

        public void Execute(int emitterIndex)
        {
            var emitter = Emitters[emitterIndex];
            var weightedDirection = float2.zero;
            var strongestAttenuation = 0f;

            for (var listenerIndex = 0; listenerIndex < ListenerCount; listenerIndex++)
            {
                var listener = Listeners[listenerIndex];
                var attenuation = EvaluateAttenuation(emitter, math.distance(emitter.Position, listener.Position));
                Accumulate(listener, emitter, attenuation, ref weightedDirection, ref strongestAttenuation);
            }

            OutputGains[emitterIndex] = Resolve(weightedDirection, strongestAttenuation);
        }

        /// <summary>Adds one listener's view of an emitter: where it sits on that listener's screen, weighted by loudness.</summary>
        internal static void Accumulate(in SplitScreenAudioListenerData listener, in SplitScreenAudioEmitterData emitter,
            float attenuation, ref float2 weightedDirection, ref float strongestAttenuation)
        {
            if (attenuation <= 0f)
                return;

            var delta = emitter.Position - listener.Position;
            var right = listener.Right;
            var rightLengthSquared = math.lengthsq(right);
            right = rightLengthSquared > 0.000001f
                ? right * math.rsqrt(rightLengthSquared)
                : new float2(1f, 0f);

            // Pan by where the sound is on this player's screen, so what you see is where you hear it.
            var width = listener.HalfWidth > 0.001f ? listener.HalfWidth : math.max(emitter.StereoWidth, 0.001f);
            var localPan = math.clamp(math.dot(delta, right) / width, -1f, 1f);
            var localViewportX = (localPan + 1f) * 0.5f;
            var screenX = listener.Viewport.x + listener.Viewport.z * localViewportX;
            var globalPan = math.clamp(screenX * 2f - 1f, -1f, 1f) * MaxPan;
            var panAngle = (globalPan + 1f) * (math.PI * 0.25f);
            var direction = new float2(math.cos(panAngle), math.sin(panAngle));

            weightedDirection += direction * attenuation;
            strongestAttenuation = math.max(strongestAttenuation, attenuation);
        }

        /// <summary>Equal-power stereo gains at the loudness of the closest listener.</summary>
        internal static float2 Resolve(float2 weightedDirection, float strongestAttenuation)
        {
            var directionLengthSquared = math.lengthsq(weightedDirection);
            return strongestAttenuation > 0f && directionLengthSquared > 0.000001f
                ? weightedDirection * math.rsqrt(directionLengthSquared) * strongestAttenuation
                : float2.zero;
        }

        /// <summary>0 at or inside the min distance, 1 at the max distance.</summary>
        internal static float NormalizedDistance(in SplitScreenAudioEmitterData emitter, float distance) =>
            math.saturate((distance - emitter.MinDistance) / math.max(emitter.MaxDistance - emitter.MinDistance, 0.001f));

        private float EvaluateAttenuation(in SplitScreenAudioEmitterData emitter, float distance)
        {
            if (distance >= emitter.MaxDistance)
                return 0f;

            if (distance <= emitter.MinDistance)
                return RolloffSamples[emitter.RolloffOffset];

            var samplePosition = NormalizedDistance(emitter, distance) * (RolloffSampleCount - 1);
            var lowerIndex = (int)samplePosition;
            var upperIndex = math.min(lowerIndex + 1, RolloffSampleCount - 1);
            var sampleFraction = samplePosition - lowerIndex;
            var offset = emitter.RolloffOffset;
            return math.lerp(RolloffSamples[offset + lowerIndex], RolloffSamples[offset + upperIndex], sampleFraction);
        }
    }
}
