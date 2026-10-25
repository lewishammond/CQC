using System;
using System.Collections.Generic;
using CQC.Game.Utils.ObjectPools;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.ParticleSim
{
    /// <summary>
    /// Keeps one pooled <see cref="Spawner"/> alive for each configured particle type.
    /// This lets independent systems emit point bursts without creating a spawner object per event.
    /// </summary>
    [DefaultExecutionOrder(-999)]
    [DisallowMultipleComponent]
    [AutoStaticsCleanup]
    public sealed partial class GlobalParticleEmitter : MonoBehaviour
    {
        private static GlobalParticleEmitter s_instance;

        private readonly Dictionary<string, Spawner> m_Emitters = new();
        private readonly HashSet<string> m_WarningKeys = new();

        public static GlobalParticleEmitter Instance
        {
            get
            {
                if (s_instance != null)
                    return s_instance;

                s_instance = FindAnyObjectByType<GlobalParticleEmitter>(
                    FindObjectsInactive.Include);
                if (s_instance != null)
                    return s_instance;

                var emitterObject = new GameObject(nameof(GlobalParticleEmitter));
                s_instance = emitterObject.AddComponent<GlobalParticleEmitter>();
                return s_instance;
            }
        }

        public void EmitPointBursts(
            AssetReferenceGameObject emitterPrefab,
            IReadOnlyList<Spawner.PointBurst> bursts,
            bool useUnmodulatedStartColour = false)
        {
            if (bursts == null || bursts.Count == 0 ||
                !TryGetEmitter(emitterPrefab, out Spawner emitter))
            {
                return;
            }

            try
            {
                if (useUnmodulatedStartColour)
                    emitter.UseUnmodulatedStartColour();
                else
                    emitter.UseAuthoredColourOverLifetime();

                emitter.SpawnPointBursts(bursts);
            }
            catch (Exception exception)
            {
                LogWarning(
                    emitterPrefab,
                    $"Particle emission was skipped: {exception.Message}");
            }
        }

        /// <summary>Emits particles whose motion, size, lifetime and colour the caller has fully worked out.</summary>
        public void EmitParticles(
            AssetReferenceGameObject emitterPrefab,
            ReadOnlySpan<Spawner.ParticleEmission> particles,
            bool useUnmodulatedStartColour = false)
        {
            if (particles.Length == 0 || !TryGetEmitter(emitterPrefab, out Spawner emitter))
                return;

            try
            {
                if (useUnmodulatedStartColour)
                    emitter.UseUnmodulatedStartColour();
                else
                    emitter.UseAuthoredColourOverLifetime();

                emitter.Emit(particles);
            }
            catch (Exception exception)
            {
                LogWarning(
                    emitterPrefab,
                    $"Particle emission was skipped: {exception.Message}");
            }
        }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;
        }

        private void OnDestroy()
        {
            foreach (Spawner emitter in m_Emitters.Values)
            {
                if (emitter == null)
                    continue;

                emitter.SetKeepAlive(false);
                emitter.Stop(true);
                emitter.Return();
            }

            m_Emitters.Clear();
            m_WarningKeys.Clear();
            if (s_instance == this)
                s_instance = null;
        }

        private bool TryGetEmitter(
            AssetReferenceGameObject emitterPrefab,
            out Spawner emitter)
        {
            emitter = null;
            if (emitterPrefab == null || !emitterPrefab.RuntimeKeyIsValid())
                return false;

            string key = emitterPrefab.AssetGUID;
            if (m_Emitters.TryGetValue(key, out emitter) && emitter != null)
                return true;

            try
            {
                var poolManager = PrefabPoolManager.Instance;
                if (!poolManager.IsLoaded || poolManager.HasLoadFailed)
                {
                    LogWarning(emitterPrefab, "Particle emission was skipped because object pools are not ready.");
                    return false;
                }

                GameObjectPool emitterPool = poolManager.GetPool(emitterPrefab);
                GameObject emitterObject = emitterPool.Pool.Get();
                if (!emitterObject.TryGetComponent(out emitter))
                {
                    emitterPool.Pool.Release(emitterObject);
                    LogWarning(emitterPrefab, "The configured particle emitter prefab has no Spawner component.");
                    return false;
                }

                emitter.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                emitter.SetKeepAlive(true);
                m_Emitters[key] = emitter;
                return true;
            }
            catch (Exception exception)
            {
                LogWarning(emitterPrefab, $"Particle emission was skipped: {exception.Message}");
                emitter = null;
                return false;
            }
        }

        private void LogWarning(AssetReferenceGameObject emitterPrefab, string message)
        {
            string key = emitterPrefab != null ? emitterPrefab.AssetGUID : "missing";
            if (!m_WarningKeys.Add(key))
                return;

            Debug.LogWarning(message, this);
        }
    }
}
