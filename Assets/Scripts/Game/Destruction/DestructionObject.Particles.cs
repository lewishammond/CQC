using CQC.Game.ParticleSim;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        private readonly System.Collections.Generic.List<Spawner.PointBurst> m_CollisionParticleBursts = new(8);

        private void EmitCollisionParticles()
        {
            m_CollisionParticleBursts.Clear();
            for (int i = 0; i < runningCollisionJobs.Count; i++)
            {
                TextureCollisionPoint hit = runningCollisionJobs[i].Output[0];
                if (!hit.IsInsideSprite ||
                    runningCollisionJobs[i].DestroyedPixelCount[0] == 0)
                    continue;

                Color color = (Color)hit.Color * spriteRenderer.color;
                // Collision2D reports the contact normal with the opposite winding for this
                // receiver, so reverse it to aim the burst back out from the impact.
                var heading = Mathf.Atan2(-runningCollisionJobs[i].ImpactNormal.y,
                    -runningCollisionJobs[i].ImpactNormal.x) * Mathf.Rad2Deg;
                m_CollisionParticleBursts.Add(new Spawner.PointBurst
                {
                    Count = settings.CollisionParticleBurstCount,
                    Position = new Vector3(
                        hit.WorldPosition.x,
                        hit.WorldPosition.y,
                        spriteRenderer.transform.position.z),
                    StartColour = color,
                    WorldDirectionAngle = heading
                });
            }

            if (m_CollisionParticleBursts.Count > 0)
                EmitParticles(m_CollisionParticleBursts);
        }

        private void EmitParticles(System.Collections.Generic.IReadOnlyList<Spawner.PointBurst> bursts)
        {
            var spawnerPrefab = settings.CollisionParticleSpawnerPrefab;
            if (spawnerPrefab == null || !spawnerPrefab.RuntimeKeyIsValid())
                return;

            GameObjectPool spawnerPool;
            GameObject spawnerObject;
            try
            {
                var poolManager = PrefabPoolManager.Instance;
                if (!poolManager.IsLoaded || poolManager.HasLoadFailed)
                {
                    LogCollisionParticleWarning(
                        $"{nameof(DestructionObject)} collision particles were skipped because " +
                        $"{nameof(PrefabPoolManager)} is not ready.");
                    return;
                }

                spawnerPool = poolManager.GetPool(spawnerPrefab);
                spawnerObject = spawnerPool.Pool.Get();
            }
            catch (System.Exception exception)
            {
                LogCollisionParticleWarning(
                    $"{nameof(DestructionObject)} collision particles were skipped: " +
                    exception.Message);
                return;
            }

            if (!spawnerObject.TryGetComponent(out Spawner spawner))
            {
                spawnerPool.Pool.Release(spawnerObject);
                LogCollisionParticleWarning(
                    "The configured collision particle spawner prefab has no Spawner component.");
                return;
            }

            spawnerObject.transform.SetPositionAndRotation(
                bursts[0].Position,
                Quaternion.Euler(0f, 0f, bursts[0].WorldDirectionAngle));
            try
            {
                // The sampled texture colour is the particle colour. Do not multiply it
                // by this shared prefab's artistic yellow/red colour gradient.
                spawner.UseUnmodulatedStartColour();
                spawner.SpawnPointBursts(bursts);
            }
            catch (System.Exception exception)
            {
                spawnerPool.Pool.Release(spawnerObject);
                LogCollisionParticleWarning(
                    $"{nameof(DestructionObject)} collision particles were skipped: " +
                    exception.Message);
            }
        }

        private void LogCollisionParticleWarning(string message)
        {
            if (m_CollisionParticleWarningLogged)
                return;

            m_CollisionParticleWarningLogged = true;
            Debug.LogWarning(message, this);
        }
    }
}
