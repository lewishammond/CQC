using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Physics
{
    /// <summary>
    /// Brings a Transform up to date with its body. Bodies whose <see cref="PhysicsBody.transformWriteMode"/> is
    /// <see cref="PhysicsBody.TransformWriteMode.Off"/> (such as rocks spinning off-screen) still move, but their
    /// Transform stays where it was last written; call this before anything reads that Transform.
    /// </summary>
    public static class PhysicsTransformSync
    {
        /// <summary>Writes the body's pose to its Transform if the body moves without writing it itself.</summary>
        public static void SyncIfNotWritten(PhysicsBody body)
        {
            if (body.isValid &&
                body.type != PhysicsBody.BodyType.Static &&
                body.transformWriteMode == PhysicsBody.TransformWriteMode.Off)
            {
                WriteTransform(body);
            }
        }

        /// <summary>
        /// Writes the body's pose to its Transform without a transform-change event, so the body isn't teleported
        /// back onto a pose it already has.
        /// </summary>
        public static void WriteTransform(PhysicsBody body)
        {
            Transform transform = body.isValid ? body.transformObject : null;
            if (transform == null)
                return;

            Vector2 position2D = body.position;
            var position = new Vector3(position2D.x, position2D.y, transform.position.z);
            Quaternion rotation = Quaternion.Euler(0f, 0f, body.rotation.degrees);
            PhysicsWorld.SetTransform(transform, ref position, ref rotation, false);
        }
    }
}
