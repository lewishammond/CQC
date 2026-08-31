using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        [SerializeField] private Collider2D targetCollider;

        private PolygonCollider2D runtimePolygonCollider;

        private void ApplyColliderPaths()
        {
            PolygonCollider2D polygonCollider = GetOrCreatePolygonCollider();
            polygonCollider.enabled = false;
            polygonCollider.pathCount = colliderPathRanges.Length;

            for (int pathIndex = 0;
                 pathIndex < colliderPathRanges.Length;
                 pathIndex++)
            {
                int2 range = colliderPathRanges[pathIndex];
                var path = new Vector2[range.y];

                for (int pointIndex = 0; pointIndex < range.y; pointIndex++)
                {
                    float2 point = colliderVertices[range.x + pointIndex];
                    path[pointIndex] = new Vector2(point.x, point.y);
                }

                polygonCollider.SetPath(pathIndex, path);
            }

            if (targetCollider != null && targetCollider != polygonCollider)
                targetCollider.enabled = false;

            polygonCollider.enabled = colliderPathRanges.Length > 0;
        }

        private PolygonCollider2D GetOrCreatePolygonCollider()
        {
            if (runtimePolygonCollider != null)
                return runtimePolygonCollider;

            runtimePolygonCollider = targetCollider as PolygonCollider2D;
            if (runtimePolygonCollider != null)
                return runtimePolygonCollider;

            runtimePolygonCollider = gameObject.AddComponent<PolygonCollider2D>();

            if (targetCollider == null)
                return runtimePolygonCollider;

            runtimePolygonCollider.sharedMaterial = targetCollider.sharedMaterial;
            runtimePolygonCollider.isTrigger = targetCollider.isTrigger;
            runtimePolygonCollider.usedByEffector = targetCollider.usedByEffector;
            // Collider2D.density is only writable for a dynamic Rigidbody2D using
            // auto mass. Destructible scenery commonly has no Rigidbody2D (or a
            // static/kinematic one), where assigning density logs a native error.
            var rigidbody = targetCollider.attachedRigidbody;
            if (rigidbody != null &&
                rigidbody.bodyType == RigidbodyType2D.Dynamic &&
                rigidbody.useAutoMass)
            {
                runtimePolygonCollider.density = targetCollider.density;
            }
            runtimePolygonCollider.offset = targetCollider.offset;
            return runtimePolygonCollider;
        }
    }
}
