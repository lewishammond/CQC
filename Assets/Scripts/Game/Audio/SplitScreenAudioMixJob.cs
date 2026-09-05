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
                var delta = emitter.Position - listener.Position;
                var distance = math.length(delta);
                var attenuation = EvaluateAttenuation(emitter, distance);
                if (attenuation <= 0f)
                    continue;

                var right = listener.Right;
                var rightLengthSquared = math.lengthsq(right);
                right = rightLengthSquared > 0.000001f
                    ? right * math.rsqrt(rightLengthSquared)
                    : new float2(1f, 0f);

                var localPan = math.clamp(math.dot(delta, right) / math.max(emitter.StereoWidth, 0.001f), -1f, 1f);
                var localViewportX = (localPan + 1f) * 0.5f;
                var screenX = listener.Viewport.x + listener.Viewport.z * localViewportX;
                var globalPan = math.clamp(screenX * 2f - 1f, -1f, 1f);
                var panAngle = (globalPan + 1f) * (math.PI * 0.25f);
                var direction = new float2(math.cos(panAngle), math.sin(panAngle));

                weightedDirection += direction * attenuation;
                strongestAttenuation = math.max(strongestAttenuation, attenuation);
            }

            var directionLengthSquared = math.lengthsq(weightedDirection);
            OutputGains[emitterIndex] = strongestAttenuation > 0f && directionLengthSquared > 0.000001f
                ? weightedDirection * math.rsqrt(directionLengthSquared) * strongestAttenuation
                : float2.zero;
        }

        private float EvaluateAttenuation(in SplitScreenAudioEmitterData emitter, float distance)
        {
            if (distance >= emitter.MaxDistance)
                return 0f;

            if (distance <= emitter.MinDistance)
                return RolloffSamples[emitter.RolloffOffset];

            var normalizedDistance = math.saturate((distance - emitter.MinDistance) /
                                                   math.max(emitter.MaxDistance - emitter.MinDistance, 0.001f));
            var samplePosition = normalizedDistance * (RolloffSampleCount - 1);
            var lowerIndex = (int)samplePosition;
            var upperIndex = math.min(lowerIndex + 1, RolloffSampleCount - 1);
            var sampleFraction = samplePosition - lowerIndex;
            var offset = emitter.RolloffOffset;
            return math.lerp(RolloffSamples[offset + lowerIndex], RolloffSamples[offset + upperIndex], sampleFraction);
        }
    }
}
