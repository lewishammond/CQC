using System.Collections.Generic;
using Unity.Collections;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Physics
{
    /// <summary>
    /// Transform interpolation for bodies set to <see cref="PhysicsBody.TransformWriteMode.Interpolate"/>.
    /// <para>
    /// The world is stepped by script, and in that mode Physics Core only writes each body's current pose, so a
    /// body's transform moves once per fixed step (50 Hz) however fast the game renders. Anything that moves
    /// smoothly next to it (particles, the camera, speed lines) then shows that stepping as judder.
    /// </para>
    /// <para>
    /// Each step records the pose an interpolated body had before and after the simulation; each frame its
    /// transform is drawn between the two by how far the frame is through the next step, written without a
    /// transform-change event so the body is not teleported. Before the next step the true pose is put back,
    /// so fixed-update code and the change check see the real body. A transform that something else moved
    /// in the meantime (a teleport) is left alone for the change check to pick up.
    /// </para>
    /// </summary>
    public static partial class PhysicsStepper2D
    {
        private struct InterpolatedPose
        {
            public PhysicsBody Body;
            public Transform Transform;
            public Vector2 PreviousPosition;
            public float PreviousDegrees;
            public Vector2 CurrentPosition;
            public float CurrentDegrees;
            // The pose last written to the transform (by the step or the per-frame interpolation), to tell it
            // apart from a teleport.
            public Vector3 DrawnPosition;
            public Quaternion DrawnRotation;
        }

        private static readonly List<InterpolatedPose> s_Interpolated = new();
        private static bool s_DrawnInterpolated;

        // Before the simulation: put back the true poses, and remember them as each body's previous pose.
        private static void CaptureInterpolationStart(PhysicsWorld world)
        {
            RestoreTruePoses();
            s_Interpolated.Clear();

            using NativeArray<PhysicsBody> bodies = world.GetBodies(Allocator.Temp);
            foreach (PhysicsBody body in bodies)
            {
                // Static bodies never move on their own, so there is nothing to interpolate.
                if (!body.isValid || body.type == PhysicsBody.BodyType.Static ||
                    body.transformWriteMode != PhysicsBody.TransformWriteMode.Interpolate)
                    continue;

                Transform transform = body.transformObject;
                if (transform == null)
                    continue;

                s_Interpolated.Add(new InterpolatedPose
                {
                    Body = body,
                    Transform = transform,
                    PreviousPosition = body.position,
                    PreviousDegrees = body.rotation.degrees,
                });
            }
        }

        // After the simulation: record where each body ended up.
        private static void CaptureInterpolationEnd()
        {
            for (int i = s_Interpolated.Count - 1; i >= 0; i--)
            {
                InterpolatedPose pose = s_Interpolated[i];
                if (!pose.Body.isValid || pose.Transform == null)
                {
                    s_Interpolated.RemoveAt(i);
                    continue;
                }

                pose.CurrentPosition = pose.Body.position;
                pose.CurrentDegrees = pose.Body.rotation.degrees;
                pose.DrawnPosition = pose.Transform.position;
                pose.DrawnRotation = pose.Transform.rotation;
                s_Interpolated[i] = pose;
            }
        }

        /// <summary>Draws each interpolated body between its last two step poses for this frame.</summary>
        internal static void DrawInterpolatedPoses()
        {
            if (s_Interpolated.Count == 0)
                return;

            float alpha = Time.fixedDeltaTime > 0f
                ? Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime)
                : 1f;

            for (int i = s_Interpolated.Count - 1; i >= 0; i--)
            {
                InterpolatedPose pose = s_Interpolated[i];
                if (pose.Transform == null)
                    continue;

                // Moved by something else since the last write (a teleport): stop interpolating it so the
                // change check sees the new pose instead of it being drawn over.
                if (WasMovedExternally(pose))
                {
                    s_Interpolated.RemoveAt(i);
                    continue;
                }

                Vector2 position = Vector2.LerpUnclamped(pose.PreviousPosition, pose.CurrentPosition, alpha);
                float degrees = Mathf.LerpAngle(pose.PreviousDegrees, pose.CurrentDegrees, alpha);
                var drawnPosition = new Vector3(position.x, position.y, pose.Transform.position.z);
                Quaternion drawnRotation = Quaternion.Euler(0f, 0f, degrees);
                PhysicsWorld.SetTransform(pose.Transform, ref drawnPosition, ref drawnRotation, false);

                pose.DrawnPosition = drawnPosition;
                pose.DrawnRotation = drawnRotation;
                s_Interpolated[i] = pose;
            }

            s_DrawnInterpolated = true;
        }

        private static bool WasMovedExternally(in InterpolatedPose pose) =>
            pose.Transform.position != pose.DrawnPosition || pose.Transform.rotation != pose.DrawnRotation;

        private static void RestoreTruePoses()
        {
            if (!s_DrawnInterpolated)
                return;

            s_DrawnInterpolated = false;
            foreach (InterpolatedPose pose in s_Interpolated)
            {
                if (pose.Transform == null || !pose.Body.isValid)
                    continue;

                // Moved by something else since it was drawn: that's a teleport for the change check, keep it.
                if (WasMovedExternally(pose))
                    continue;

                var position = new Vector3(pose.CurrentPosition.x, pose.CurrentPosition.y, pose.DrawnPosition.z);
                Quaternion rotation = Quaternion.Euler(0f, 0f, pose.CurrentDegrees);
                PhysicsWorld.SetTransform(pose.Transform, ref position, ref rotation, false);
            }
        }
    }

    /// <summary>Draws interpolated bodies before any other script's Update reads their transforms.</summary>
    [DefaultExecutionOrder(int.MinValue)]
    internal sealed class PhysicsInterpolationDraw : MonoBehaviour
    {
        private void Update() => PhysicsStepper2D.DrawInterpolatedPoses();
    }
}
