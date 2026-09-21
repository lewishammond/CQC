using UnityEngine;

namespace CQC.Game.Utils
{
    public static class GizmosExtensions
    {
        public static void DrawArrow(Vector3 from, Vector3 to, float headLength = 0.25f, float headAngle = 20f)
        {
            Vector3 direction = to - from;
            Gizmos.DrawLine(from, to);

            if (direction.sqrMagnitude <= Mathf.Epsilon || headLength <= 0f)
            {
                return;
            }

            Vector3 forward = direction.normalized;
            Vector3 side = Vector3.Cross(forward, Vector3.up);

            if (side.sqrMagnitude <= Mathf.Epsilon)
            {
                side = Vector3.Cross(forward, Vector3.right);
            }

            side.Normalize();
            Vector3 otherSide = Vector3.Cross(forward, side).normalized;
            float headRadians = headAngle * Mathf.Deg2Rad;
            float headBaseLength = headLength * Mathf.Cos(headRadians);
            float headWidth = headLength * Mathf.Sin(headRadians);
            Vector3 headBase = to - forward * headBaseLength;

            Gizmos.DrawLine(to, headBase + side * headWidth);
            Gizmos.DrawLine(to, headBase - side * headWidth);

            if (otherSide.sqrMagnitude > Mathf.Epsilon)
            {
                Gizmos.DrawLine(to, headBase + otherSide * headWidth);
                Gizmos.DrawLine(to, headBase - otherSide * headWidth);
            }
        }

        public static void DrawArrow2D(Vector3 from, Vector3 to, float headLength = 0.25f, float headAngle = 20f)
        {
            Vector2 direction = to - from;
            Gizmos.DrawLine(from, to);

            if (direction.sqrMagnitude <= Mathf.Epsilon || headLength <= 0f)
            {
                return;
            }

            Vector3 forward = direction.normalized;
            float headRadians = headAngle * Mathf.Deg2Rad;
            Vector3 headBase = to - forward * (headLength * Mathf.Cos(headRadians));
            Vector3 perpendicular = new Vector3(-forward.y, forward.x, 0f) * (headLength * Mathf.Sin(headRadians));

            Gizmos.DrawLine(to, headBase + perpendicular);
            Gizmos.DrawLine(to, headBase - perpendicular);
        }

        public static void DrawCircle2D(
            Vector3 center,
            float radius,
            int segments = 64)
        {
            if (radius <= 0f)
                return;

            segments = Mathf.Max(3, segments);

            float step = Mathf.PI * 2f / segments;

            Vector3 previous = center + Vector3.right * radius;

            for (int i = 1; i <= segments; i++)
            {
                float angle = step * i;

                Vector3 next = center + new Vector3(
                    Mathf.Cos(angle) * radius,
                    Mathf.Sin(angle) * radius,
                    0f
                );

                Gizmos.DrawLine(previous, next);

                previous = next;
            }
        }
    }
}