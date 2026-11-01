using System;
using System.Linq;
using CQC.Game.Audio.Editor;
using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Audio.Tests
{
    public sealed class SplitScreenAudioTests
    {
        private const string AuditSettingsPath = "Assets/Settings/SplitScreenAudioAuditSettings.asset";

        [Test]
        public void MixJob_MutesAnEmitterWhenThereAreNoListeners()
        {
            var listeners = new NativeArray<SplitScreenAudioListenerData>(1, Allocator.TempJob);
            var emitters = new NativeArray<SplitScreenAudioEmitterData>(1, Allocator.TempJob);
            var rolloff = CreateFlatRolloff();
            var output = new NativeArray<float2>(1, Allocator.TempJob);
            emitters[0] = CreateEmitter(float2.zero);

            new SplitScreenAudioMixJob
            {
                Listeners = listeners,
                ListenerCount = 0,
                Emitters = emitters,
                RolloffSamples = rolloff,
                OutputGains = output
            }.Schedule(1, 1).Complete();

            Assert.That(output[0], Is.EqualTo(float2.zero));
            Dispose(listeners, emitters, rolloff, output);
        }

        [Test]
        public void MixJob_MapsWorldDirectionIntoTheListenerViewport()
        {
            var listeners = new NativeArray<SplitScreenAudioListenerData>(1, Allocator.TempJob);
            var emitters = new NativeArray<SplitScreenAudioEmitterData>(1, Allocator.TempJob);
            var rolloff = CreateFlatRolloff();
            var output = new NativeArray<float2>(1, Allocator.TempJob);
            listeners[0] = CreateListener(new float4(0f, 0f, 0.5f, 1f));
            emitters[0] = CreateEmitter(float2.zero);

            new SplitScreenAudioMixJob
            {
                Listeners = listeners,
                ListenerCount = 1,
                Emitters = emitters,
                RolloffSamples = rolloff,
                OutputGains = output
            }.Schedule(1, 1).Complete();

            Assert.That(output[0].x, Is.GreaterThan(output[0].y));
            Assert.That(math.length(output[0]), Is.EqualTo(1f).Within(0.001f));
            Dispose(listeners, emitters, rolloff, output);
        }

        [Test]
        public void MixJob_NormalizesOppositeViewportContributions()
        {
            var listeners = new NativeArray<SplitScreenAudioListenerData>(2, Allocator.TempJob);
            var emitters = new NativeArray<SplitScreenAudioEmitterData>(1, Allocator.TempJob);
            var rolloff = CreateFlatRolloff();
            var output = new NativeArray<float2>(1, Allocator.TempJob);
            listeners[0] = CreateListener(new float4(0f, 0f, 0.5f, 1f));
            listeners[1] = CreateListener(new float4(0.5f, 0f, 0.5f, 1f));
            emitters[0] = CreateEmitter(float2.zero);

            new SplitScreenAudioMixJob
            {
                Listeners = listeners,
                ListenerCount = 2,
                Emitters = emitters,
                RolloffSamples = rolloff,
                OutputGains = output
            }.Schedule(1, 1).Complete();

            Assert.That(output[0].x, Is.EqualTo(output[0].y).Within(0.001f));
            Assert.That(math.length(output[0]), Is.EqualTo(1f).Within(0.001f));
            Dispose(listeners, emitters, rolloff, output);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(8)]
        [TestCase(16)]
        public void MixJob_SupportsArbitraryListenerCounts(int listenerCount)
        {
            var listeners = new NativeArray<SplitScreenAudioListenerData>(listenerCount, Allocator.TempJob);
            var emitters = new NativeArray<SplitScreenAudioEmitterData>(1, Allocator.TempJob);
            var rolloff = CreateFlatRolloff();
            var output = new NativeArray<float2>(1, Allocator.TempJob);
            for (var index = 0; index < listenerCount; index++)
                listeners[index] = CreateListener(new float4(0f, 0f, 1f, 1f));
            emitters[0] = CreateEmitter(float2.zero);

            new SplitScreenAudioMixJob
            {
                Listeners = listeners,
                ListenerCount = listenerCount,
                Emitters = emitters,
                RolloffSamples = rolloff,
                OutputGains = output
            }.Schedule(1, 1).Complete();

            Assert.That(math.all(math.isfinite(output[0])), Is.True);
            Assert.That(math.length(output[0]), Is.EqualTo(1f).Within(0.001f));
            Dispose(listeners, emitters, rolloff, output);
        }

        [Test]
        public void AudioFilter_InterpolatesStereoGainsWithoutChangingBufferSize()
        {
            var gameObject = new GameObject("Audio Filter Test", typeof(AudioSource), typeof(SplitScreenAudioEmitter));
            var emitter = gameObject.GetComponent<SplitScreenAudioEmitter>();
            var samples = Enumerable.Repeat(1f, 8).ToArray();
            try
            {
                emitter.SetTargetGains(new float2(1f, 0f));
                emitter.ProcessAudioBuffer(samples, 2);

                Assert.That(samples, Has.Length.EqualTo(8));
                Assert.That(samples[0], Is.GreaterThan(0f));
                Assert.That(samples[1], Is.EqualTo(0f).Within(0.0001f));
                Assert.That(samples[6], Is.EqualTo(1f).Within(0.0001f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void MixJob_PansBySoundPositionOnTheListenersScreen()
        {
            var listener = CreateListener(new float4(0f, 0f, 1f, 1f));
            listener.HalfWidth = 20f;
            var emitter = CreateEmitter(new float2(10f, 0f));
            var direction = float2.zero;
            var strongest = 0f;

            SplitScreenAudioMixJob.Accumulate(listener, emitter, 1f, ref direction, ref strongest);
            var gains = SplitScreenAudioMixJob.Resolve(direction, strongest);

            // Halfway to the right edge of a 40-unit-wide view: right of centre, but not hard right.
            Assert.That(gains.y, Is.GreaterThan(gains.x));
            Assert.That(gains.x, Is.GreaterThan(0.3f));
        }

        [Test]
        public void MixJob_NeverPansFullyIntoOneEar()
        {
            var listener = CreateListener(new float4(0f, 0f, 1f, 1f));
            listener.HalfWidth = 10f;
            var direction = float2.zero;
            var strongest = 0f;

            SplitScreenAudioMixJob.Accumulate(listener, CreateEmitter(new float2(-50f, 0f)), 1f, ref direction, ref strongest);
            var gains = SplitScreenAudioMixJob.Resolve(direction, strongest);

            Assert.That(gains.y, Is.GreaterThan(0.05f));
            Assert.That(gains.x, Is.GreaterThan(gains.y));
        }

        [Test]
        public void AudioFilter_MufflesQuietFarSoundsButNotNearOnes()
        {
            var gameObject = new GameObject("Muffle Test", typeof(AudioSource), typeof(SplitScreenAudioEmitter));
            var emitter = gameObject.GetComponent<SplitScreenAudioEmitter>();
            try
            {
                emitter.Configure(0f, 10f, null, 1f);
                Assert.That(Energy(emitter, 1f), Is.EqualTo(1f).Within(0.0001f), "Near sound passes unfiltered.");
                // An alternating (Nyquist) signal is pure treble: the low-pass should strip most of it when far.
                Assert.That(Energy(emitter, 0.2f), Is.LessThan(0.25f), "Far sound loses its top end.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        /// <summary>Plays a few buffers of mono treble at a steady gain, returns the last buffer's level relative to that gain.</summary>
        private static float Energy(SplitScreenAudioEmitter emitter, float gain)
        {
            var samples = new float[256];
            for (var pass = 0; pass < 4; pass++)
            {
                for (var i = 0; i < samples.Length; i++)
                    samples[i] = (i & 1) == 0 ? 1f : -1f;
                // Mono output uses the average of both gains; loudness (nearness) is their length.
                emitter.SetTargetGains(new float2(gain, gain) / math.SQRT2);
                emitter.ProcessAudioBuffer(samples, 1);
            }

            var peak = 0f;
            for (var i = samples.Length / 2; i < samples.Length; i++)
                peak = math.max(peak, math.abs(samples[i]));
            return peak / (gain / math.SQRT2);
        }

        [Test]
        public void ProjectAudioSources_HaveSplitEmittersOrDocumentedExceptions()
        {
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<SplitScreenAudioAuditSettings>(AuditSettingsPath);
            Assert.That(settings, Is.Not.Null, $"Missing required audit settings asset at '{AuditSettingsPath}'.");
            Assert.That(settings.GetEntriesMissingReasons().ToArray(), Is.Empty, "Every audio audit exception needs a reason.");

            var violations = SplitScreenAudioAudit.FindViolations(settings);
            Assert.That(violations, Is.Empty, "AudioSources need SplitScreenAudioEmitter or an exact documented exception:\n" +
                                              string.Join("\n", violations));
        }

        [Test]
        public void Audit_RequiresTheEmitterOnTheSameGameObjectUnlessExcepted()
        {
            var root = new GameObject("Root");
            var child = new GameObject("Sound");
            child.transform.SetParent(root.transform);
            var source = child.AddComponent<AudioSource>();
            var settings = ScriptableObject.CreateInstance<SplitScreenAudioAuditSettings>();
            try
            {
                Assert.That(SplitScreenAudioAudit.IsMissingEmitter(source, "Assets/Test.prefab", "Root/Sound", settings), Is.True);
                child.AddComponent<SplitScreenAudioEmitter>();
                Assert.That(SplitScreenAudioAudit.IsMissingEmitter(source, "Assets/Test.prefab", "Root/Sound", settings), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Audit_ExcludesThirdPartyAndSampleContent()
        {
            Assert.That(SplitScreenAudioAudit.ShouldScanPath("Assets/Prefabs/Weapon.prefab"), Is.True);
            Assert.That(SplitScreenAudioAudit.ShouldScanPath("Assets/3rdParty/Example.prefab"), Is.False);
            Assert.That(SplitScreenAudioAudit.ShouldScanPath("Assets/Samples/Example.prefab"), Is.False);
        }

        private static NativeArray<float> CreateFlatRolloff()
        {
            var samples = new NativeArray<float>(SplitScreenAudioMixJob.RolloffSampleCount, Allocator.TempJob);
            for (var index = 0; index < samples.Length; index++)
                samples[index] = 1f;
            return samples;
        }

        private static SplitScreenAudioEmitterData CreateEmitter(float2 position)
        {
            return new SplitScreenAudioEmitterData
            {
                Position = position,
                MinDistance = 0f,
                MaxDistance = 100f,
                StereoWidth = 5f,
                RolloffOffset = 0
            };
        }

        private static SplitScreenAudioListenerData CreateListener(float4 viewport)
        {
            return new SplitScreenAudioListenerData
            {
                Position = float2.zero,
                Right = new float2(1f, 0f),
                Viewport = viewport
            };
        }

        private static void Dispose(
            NativeArray<SplitScreenAudioListenerData> listeners,
            NativeArray<SplitScreenAudioEmitterData> emitters,
            NativeArray<float> rolloff,
            NativeArray<float2> output)
        {
            listeners.Dispose();
            emitters.Dispose();
            rolloff.Dispose();
            output.Dispose();
        }
    }
}
