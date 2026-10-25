using System;
using CQC.Game.ParticleSim;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        /// <summary>
        /// How this object's debris moves, replacing the shared collision spawner's own ranges. Used for
        /// small or moving objects (e.g. ships) where the shared wall debris is too fast and too small to see.
        /// </summary>
        [Serializable]
        public struct DebrisMotion
        {
            [Tooltip("Debris speed range away from the impact, in world units per second.")]
            public Vector2 Speed;

            [Tooltip("Debris start size range, in world units.")]
            public Vector2 Size;

            [Tooltip("Debris lifetime range, in seconds.")]
            public Vector2 Lifetime;

            [Range(0f, 360f)]
            [Tooltip("Spread of the debris around the impact normal, in degrees.")]
            public float ConeAngle;

            [Range(0f, 1f)]
            [Tooltip("How much of this object's own velocity the debris keeps, so it stays near a moving object.")]
            public float InheritVelocity;

            public static DebrisMotion Default => new()
            {
                Speed = new Vector2(1f, 3.5f),
                Size = new Vector2(0.04f, 0.08f),
                Lifetime = new Vector2(0.6f, 1.4f),
                ConeAngle = 100f,
                InheritVelocity = 1f
            };
        }

        [Header("Debris")]
        [SerializeField]
        [Tooltip(
            "Use this object's own debris motion instead of the shared collision spawner's speed, size and lifetime.")]
        private bool customDebris;

        [SerializeField] private DebrisMotion debris = DebrisMotion.Default;

        private readonly System.Collections.Generic.List<Spawner.PointBurst> m_CollisionParticleBursts = new(8);
        private Spawner.ParticleEmission[] m_DebrisEmissions = Array.Empty<Spawner.ParticleEmission>();

        private void EmitCollisionParticles()
        {
            if (customDebris)
            {
                EmitCustomDebris();
                return;
            }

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
                GlobalParticleEmitter.Instance.EmitPointBursts(
                    settings.CollisionParticleSpawnerPrefab,
                    m_CollisionParticleBursts,
                    useUnmodulatedStartColour: true);
        }

        private void EmitCustomDebris()
        {
            int perHit = settings.CollisionParticleBurstCount;
            int required = perHit * runningCollisionJobs.Count;
            if (m_DebrisEmissions.Length < required)
                m_DebrisEmissions = new Spawner.ParticleEmission[Mathf.NextPowerOfTwo(required)];

            int count = 0;
            float halfCone = debris.ConeAngle * 0.5f;
            for (int i = 0; i < runningCollisionJobs.Count; i++)
            {
                RunningCollisionJob job = runningCollisionJobs[i];
                TextureCollisionPoint hit = job.Output[0];
                if (!hit.IsInsideSprite || job.DestroyedPixelCount[0] == 0)
                    continue;

                Color color = (Color)hit.Color * spriteRenderer.color;
                float heading = Mathf.Atan2(-job.ImpactNormal.y, -job.ImpactNormal.x) * Mathf.Rad2Deg;
                Vector2 inherited = job.CarrierVelocity * debris.InheritVelocity;
                for (int p = 0; p < perHit; p++)
                {
                    float angle = (heading + UnityEngine.Random.Range(-halfCone, halfCone)) * Mathf.Deg2Rad;
                    float speed = RandomInRange(debris.Speed);
                    m_DebrisEmissions[count++] = new Spawner.ParticleEmission
                    {
                        Position = hit.WorldPosition,
                        Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                        InheritedVelocity = inherited,
                        Lifetime = RandomInRange(debris.Lifetime),
                        Size = RandomInRange(debris.Size),
                        StartColour = color
                    };
                }
            }

            if (count > 0)
                GlobalParticleEmitter.Instance.EmitParticles(
                    settings.CollisionParticleSpawnerPrefab,
                    new ReadOnlySpan<Spawner.ParticleEmission>(m_DebrisEmissions, 0, count),
                    useUnmodulatedStartColour: true);
        }

        private static float RandomInRange(Vector2 range)
        {
            return UnityEngine.Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
        }
    }
}
