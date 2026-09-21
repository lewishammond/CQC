#if UNITY_EDITOR
using UnityEngine;

namespace CQC.Game.Utils.VFX
{
    public partial class ProjectToCircle
    {
        private void OnDrawGizmos()
        {
            const float pointBackArrowLength = 1f;
            if (circleCenter == null || radius <= 0f)
                return;

            Vector3 center = circleCenter.position;
            Vector3 source = transform.position;
            Vector3 direction = transform.up.normalized;

            // Circle
            Gizmos.color = Color.white;
            GizmosExtensions.DrawCircle2D(center, radius);

            // Find where our facing direction hits the circle.
            if (!TryGetCircleIntersection(
                    source,
                    direction,
                    center,
                    radius,
                    out Vector3 projectedPosition))
            {
                return;
            }

            // Green: direction we're projecting in.
            Gizmos.color = Color.green;
            GizmosExtensions.DrawArrow2D(
                source,
                projectedPosition
            );

            // Red: show how the projected object will be facing.
            // Start at the circle edge and point a short distance back toward us.
            Vector3 pointBackDirection =
                (source - projectedPosition).normalized;

            Vector3 pointBackEnd =
                projectedPosition + pointBackDirection * pointBackArrowLength;

            Gizmos.color = Color.red;
            GizmosExtensions.DrawArrow2D(
                projectedPosition,
                pointBackEnd
            );
        }

        private static bool TryGetCircleIntersection(
            Vector3 source,
            Vector3 direction,
            Vector3 center,
            float radius,
            out Vector3 intersection)
        {
            Vector2 source2D = source;
            Vector2 center2D = center;
            Vector2 direction2D = direction.normalized;

            Vector2 offset = source2D - center2D;

            float b = 2f * Vector2.Dot(offset, direction2D);
            float c = offset.sqrMagnitude - radius * radius;

            float discriminant = b * b - 4f * c;

            if (discriminant < 0f)
            {
                intersection = default;
                return false;
            }

            float sqrt = Mathf.Sqrt(discriminant);

            float t1 = (-b - sqrt) * 0.5f;
            float t2 = (-b + sqrt) * 0.5f;

            // Pick the first intersection in front of the object.
            float t;

            if (t1 >= 0f)
                t = t1;
            else if (t2 >= 0f)
                t = t2;
            else
            {
                intersection = default;
                return false;
            }

            Vector2 hit = source2D + direction2D * t;

            intersection = new Vector3(
                hit.x,
                hit.y,
                source.z
            );

            return true;
        }
    }
}
#endif