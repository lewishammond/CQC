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
                    color);
            }
        }

        private void EmitParticles(Vector3 position, Color color)
        {
            Debug.Log("Emit Colour Particles here");
        }
    }
}
