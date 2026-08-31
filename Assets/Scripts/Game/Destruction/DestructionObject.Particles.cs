using CQC.Game.ParticleSim;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        private void EmitCollisionParticles()
        {
            for (int i = 0; i < runningCollisionJobs.Count; i++)
            {
                TextureCollisionPoint hit = runningCollisionJobs[i].Output[0];
                if (!hit.IsInsideSprite)
                    continue;

                Color color = (Color)hit.Color * spriteRenderer.color;
                EmitParticles(
                    new Vector3(
                        hit.WorldPosition.x,
                        hit.WorldPosition.y,
                        spriteRenderer.transform.position.z),
                    color,
                    runningCollisionJobs[i].ImpactNormal);
            }
        }

        private void EmitParticles(Vector3 position, Color color, Vector2 impactNormal)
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

            // Collision2D reports the contact normal with the opposite winding for this
            // receiver, so reverse it to aim the burst back out from the impact.
            float heading = Mathf.Atan2(-impactNormal.y, -impactNormal.x) * Mathf.Rad2Deg;
            spawnerObject.transform.SetPositionAndRotation(
                position,
                Quaternion.Euler(0f, 0f, heading));
            try
            {
                // The sampled texture colour is the particle colour. Do not multiply it
                // by this shared prefab's artistic yellow/red colour gradient.
                spawner.UseUnmodulatedStartColour();
                // An explosion must begin exactly at the impact point. The shared spawner
                // prefab may use a circular/box spawn region for other effects, which
                // would make particles appear to originate outside this impact cone.
                spawner.Spawn(new Spawner.SpawnParams
                {
                    Count = settings.CollisionParticleBurstCount,
                    CenterPos = position,
                    Shape = Spawner.SpawnShape.Point,
                    Direction = spawner.EmissionDirection,
                    DirectionAngle = spawner.DirectionAngle,
                    ConeAngle = spawner.ConeAngle,
                    MinMaxSpeed = spawner.SpeedRange,
                    MinMaxLifetime = spawner.LifetimeRange,
                    MinMaxSize = spawner.SizeRange,
                    MinMaxRotation = spawner.RotationRange,
                    MinMaxAngularVelocity = spawner.AngularVelocityRange
                }, color);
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
