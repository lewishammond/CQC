using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Audio
{
    // Statics are reset by hand in ResetRegistry (SubsystemRegistration).
    [NoAutoStaticsCleanup]
    [DisallowMultipleComponent]
    public sealed class SplitScreenAudioSystem : MonoBehaviour
    {
        private static readonly List<SplitScreenAudioListener2D> s_Listeners = new();
        private static readonly List<SplitScreenAudioEmitter> s_Emitters = new();
        private static readonly ProfilerMarker s_SnapshotMarker = new("SplitScreenAudio.Snapshot");
        private static readonly ProfilerMarker s_MixMarker = new("SplitScreenAudio.Mix");

        [SerializeField] private AudioListener outputListener;
        [SerializeField, Min(1)] private int jobBatchSize = 32;

        private readonly Dictionary<AudioListener, bool> m_DisabledListeners = new();
        private NativeArray<SplitScreenAudioListenerData> m_ListenerData;
        private NativeArray<SplitScreenAudioEmitterData> m_EmitterData;
        private NativeArray<float> m_RolloffSamples;
        private NativeArray<float2> m_OutputGains;

        public static SplitScreenAudioSystem Instance { get; private set; }

        /// <summary>Created by <see cref="AudioBootstrap"/> and kept across scene loads. Set before the component enables.</summary>
        internal bool IsPersistent { get; set; }

        private void Awake()
        {
            if (outputListener == null)
                outputListener = GetComponent<AudioListener>();
            if (outputListener == null)
                outputListener = gameObject.AddComponent<AudioListener>();
        }

        private void OnEnable()
        {
            if (Instance != null && Instance != this)
            {
                // The persistent system from AudioBootstrap outlives every scene; scene-placed copies step aside.
                if (!Instance.IsPersistent)
                    Debug.LogError("Only one SplitScreenAudioSystem can be enabled at a time.", this);
                enabled = false;
                return;
            }

            Instance = this;
            if (outputListener == null)
                outputListener = GetComponent<AudioListener>();
            if (outputListener == null)
                outputListener = gameObject.AddComponent<AudioListener>();
            outputListener.enabled = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
            DisableAdditionalAudioListeners();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this)
                Instance = null;

            RestoreAdditionalAudioListeners();
            DisposeNativeData();
        }

        private void LateUpdate()
        {
            RemoveInvalidRegistrations();

            using (s_SnapshotMarker.Auto())
            {
                EnsureCapacity(s_Listeners.Count, s_Emitters.Count);
                SnapshotListeners();
                SnapshotEmitters();
            }

            if (s_Emitters.Count == 0)
                return;

            using (s_MixMarker.Auto())
            {
                var job = new SplitScreenAudioMixJob
                {
                    Listeners = m_ListenerData,
                    ListenerCount = s_Listeners.Count,
                    Emitters = m_EmitterData,
                    RolloffSamples = m_RolloffSamples,
                    OutputGains = m_OutputGains
                };

                JobHandle handle = job.Schedule(s_Emitters.Count, math.max(1, jobBatchSize));
                handle.Complete();

                for (var index = 0; index < s_Emitters.Count; index++)
                    s_Emitters[index].SetTargetGains(m_OutputGains[index]);
            }
        }

        internal static void RegisterListener(SplitScreenAudioListener2D listener)
        {
            if (listener != null && !s_Listeners.Contains(listener))
                s_Listeners.Add(listener);
        }

        internal static void UnregisterListener(SplitScreenAudioListener2D listener)
        {
            s_Listeners.Remove(listener);
        }

        internal static void RegisterEmitter(SplitScreenAudioEmitter emitter)
        {
            if (emitter != null && !s_Emitters.Contains(emitter))
                s_Emitters.Add(emitter);
        }

        internal static void UnregisterEmitter(SplitScreenAudioEmitter emitter)
        {
            s_Emitters.Remove(emitter);
        }

        /// <summary>
        /// Works out an emitter's gains right now on the main thread, for a sound that is about to start:
        /// its first samples then play at the right loudness and pan instead of fading in from the
        /// pooled voice's previous position (which blurs the attack of hits and shots).
        /// </summary>
        internal static float2 EvaluateNow(SplitScreenAudioEmitter emitter)
        {
            var data = emitter.CreateSnapshot(0);
            var weightedDirection = float2.zero;
            var strongestAttenuation = 0f;
            for (var index = 0; index < s_Listeners.Count; index++)
            {
                var listener = s_Listeners[index];
                if (listener == null || !listener.isActiveAndEnabled)
                    continue;
                var snapshot = listener.CreateSnapshot();
                var attenuation = emitter.EvaluateAttenuation(math.distance(data.Position, snapshot.Position));
                SplitScreenAudioMixJob.Accumulate(snapshot, data, attenuation, ref weightedDirection, ref strongestAttenuation);
            }

            return SplitScreenAudioMixJob.Resolve(weightedDirection, strongestAttenuation);
        }

        private void OnSceneLoaded(Scene _, LoadSceneMode __)
        {
            DisableAdditionalAudioListeners();
        }

        private void SnapshotListeners()
        {
            for (var index = 0; index < s_Listeners.Count; index++)
                m_ListenerData[index] = s_Listeners[index].CreateSnapshot();
        }

        private void SnapshotEmitters()
        {
            for (var index = 0; index < s_Emitters.Count; index++)
            {
                var rolloffOffset = index * SplitScreenAudioMixJob.RolloffSampleCount;
                var emitter = s_Emitters[index];
                m_EmitterData[index] = emitter.CreateSnapshot(rolloffOffset);
                emitter.CopyRolloffSamplesTo(m_RolloffSamples, rolloffOffset);
            }
        }

        private void DisableAdditionalAudioListeners()
        {
            if (outputListener == null)
                return;

            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsInactive.Include))
            {
                if (listener == null || listener == outputListener || !listener.enabled)
                    continue;

                m_DisabledListeners.TryAdd(listener, true);
                listener.enabled = false;
            }
        }

        private void RestoreAdditionalAudioListeners()
        {
            foreach (var pair in m_DisabledListeners)
            {
                if (pair.Key != null)
                    pair.Key.enabled = pair.Value;
            }

            m_DisabledListeners.Clear();
        }

        private void RemoveInvalidRegistrations()
        {
            for (var index = s_Listeners.Count - 1; index >= 0; index--)
            {
                var listener = s_Listeners[index];
                if (listener == null || !listener.isActiveAndEnabled)
                    s_Listeners.RemoveAt(index);
            }

            for (var index = s_Emitters.Count - 1; index >= 0; index--)
            {
                var emitter = s_Emitters[index];
                if (emitter == null || !emitter.isActiveAndEnabled)
                    s_Emitters.RemoveAt(index);
            }
        }

        private void EnsureCapacity(int listenerCount, int emitterCount)
        {
            EnsureCapacity(ref m_ListenerData, listenerCount);
            EnsureCapacity(ref m_EmitterData, emitterCount);
            EnsureCapacity(ref m_OutputGains, emitterCount);
            EnsureCapacity(ref m_RolloffSamples, emitterCount * SplitScreenAudioMixJob.RolloffSampleCount);
        }

        private static void EnsureCapacity<T>(ref NativeArray<T> array, int requiredLength) where T : struct
        {
            if (array.IsCreated && array.Length >= requiredLength)
                return;

            if (array.IsCreated)
                array.Dispose();

            var capacity = math.max(1, math.ceilpow2(math.max(1, requiredLength)));
            array = new NativeArray<T>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
        }

        private void DisposeNativeData()
        {
            Dispose(ref m_ListenerData);
            Dispose(ref m_EmitterData);
            Dispose(ref m_RolloffSamples);
            Dispose(ref m_OutputGains);
        }

        private static void Dispose<T>(ref NativeArray<T> array) where T : struct
        {
            if (array.IsCreated)
                array.Dispose();
            array = default;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry()
        {
            s_Listeners.Clear();
            s_Emitters.Clear();
            Instance = null;
        }
    }
}
