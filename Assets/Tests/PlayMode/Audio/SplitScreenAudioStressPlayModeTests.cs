using System;
using System.Collections;
using System.Diagnostics;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.Audio.PlayMode.Tests
{
    public sealed class SplitScreenAudioStressPlayModeTests
    {
        [UnityTest]
        public IEnumerator MixJob_StressTestReusesBuffersAcross120FramesWithoutManagedAllocations()
        {
            const int listenerCount = 16;
            const int emitterCount = 512;
            const int frameCount = 120;
            var listeners = new NativeArray<SplitScreenAudioListenerData>(listenerCount, Allocator.Persistent);
            var emitters = new NativeArray<SplitScreenAudioEmitterData>(emitterCount, Allocator.Persistent);
            var rolloff = new NativeArray<float>(emitterCount * SplitScreenAudioMixJob.RolloffSampleCount,
                Allocator.Persistent);
            var output = new NativeArray<float2>(emitterCount, Allocator.Persistent);

            try
            {
                for (var listenerIndex = 0; listenerIndex < listenerCount; listenerIndex++)
                {
                    listeners[listenerIndex] = new SplitScreenAudioListenerData
                    {
                        Position = float2.zero,
                        Right = new float2(1f, 0f),
                        Viewport = new float4(listenerIndex / (float)listenerCount, 0f, 1f / listenerCount, 1f)
                    };
                }

                for (var emitterIndex = 0; emitterIndex < emitterCount; emitterIndex++)
                {
                    var rolloffOffset = emitterIndex * SplitScreenAudioMixJob.RolloffSampleCount;
                    emitters[emitterIndex] = new SplitScreenAudioEmitterData
                    {
                        Position = new float2(emitterIndex % 32, emitterIndex / 32),
                        MinDistance = 0f,
                        MaxDistance = 100f,
                        StereoWidth = 5f,
                        RolloffOffset = rolloffOffset
                    };
                    for (var sampleIndex = 0; sampleIndex < SplitScreenAudioMixJob.RolloffSampleCount; sampleIndex++)
                        rolloff[rolloffOffset + sampleIndex] = 1f;
                }

                var job = new SplitScreenAudioMixJob
                {
                    Listeners = listeners,
                    ListenerCount = listenerCount,
                    Emitters = emitters,
                    RolloffSamples = rolloff,
                    OutputGains = output
                };

                job.Schedule(emitterCount, 32).Complete(); // Burst warm-up, excluded from measurement.
                yield return null;

                var burstJobStopwatch = new Stopwatch();
                var allocatedBytesBefore = GC.GetAllocatedBytesForCurrentThread();
                for (var frame = 0; frame < frameCount; frame++)
                {
                    for (var emitterIndex = 0; emitterIndex < emitterCount; emitterIndex++)
                    {
                        var emitter = emitters[emitterIndex];
                        emitter.Position.x = (emitterIndex % 32) + frame * 0.01f;
                        emitters[emitterIndex] = emitter;
                    }

                    burstJobStopwatch.Start();
                    job.Schedule(emitterCount, 32).Complete();
                    burstJobStopwatch.Stop();
                    yield return null;
                }

                var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBytesBefore;
                var listenerEmitterEvaluations = (long)frameCount * emitterCount * listenerCount;
                var report =
                    $"Split-screen audio PlayMode stress: {frameCount} frames, {emitterCount} emitters, {listenerCount} listeners, " +
                    $"{listenerEmitterEvaluations:N0} listener/emitter evaluations; Burst job execution {burstJobStopwatch.Elapsed.TotalMilliseconds:F2} ms total " +
                    $"({burstJobStopwatch.Elapsed.TotalMilliseconds / frameCount:F3} ms/frame), {allocatedBytes:N0} managed bytes.";
                TestContext.Progress.WriteLine(report);
                UnityEngine.Debug.Log(report);
                Assert.That(allocatedBytes, Is.EqualTo(0), "The steady-state Burst mixing path allocated managed memory.");
                for (var emitterIndex = 0; emitterIndex < output.Length; emitterIndex++)
                {
                    Assert.That(math.all(math.isfinite(output[emitterIndex])), Is.True);
                    Assert.That(math.length(output[emitterIndex]), Is.LessThanOrEqualTo(1.001f));
                }
            }
            finally
            {
                listeners.Dispose();
                emitters.Dispose();
                rolloff.Dispose();
                output.Dispose();
            }
        }
    }
}
