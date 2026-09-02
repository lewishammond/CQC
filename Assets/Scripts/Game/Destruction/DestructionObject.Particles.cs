using CQC.Game.ParticleSim;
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
                GlobalParticleEmitter.Instance.EmitPointBursts(
                    settings.CollisionParticleSpawnerPrefab,
                    m_CollisionParticleBursts,
                    useUnmodulatedStartColour: true);
        }
    }
}
