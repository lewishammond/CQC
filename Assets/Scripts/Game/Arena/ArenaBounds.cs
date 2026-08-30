using UnityEngine;

namespace CQC.Game.Arena
{
    public class ArenaBounds : MonoBehaviour
    {
        [SerializeField] private BoxCollider2D arenaBounds;
        [SerializeField] private Camera boundsCamera;

        public BoxCollider2D Collider => arenaBounds;

        public void SnapToCameraBounds(Camera cameraToUse)
        {
            if (arenaBounds == null)
                arenaBounds = GetComponent<BoxCollider2D>();

            if (arenaBounds == null || cameraToUse == null)
            {
                Debug.LogWarning("ArenaBounds needs a BoxCollider2D and a camera to snap.", this);
                return;
            }

            float depth = Vector3.Dot(
                transform.position - cameraToUse.transform.position,
                cameraToUse.transform.forward);

            Vector3[] worldCorners =
            {
                cameraToUse.ViewportToWorldPoint(new Vector3(0f, 0f, depth)),
                cameraToUse.ViewportToWorldPoint(new Vector3(0f, 1f, depth)),
                cameraToUse.ViewportToWorldPoint(new Vector3(1f, 0f, depth)),
                cameraToUse.ViewportToWorldPoint(new Vector3(1f, 1f, depth))
            };

            Vector2 min = new(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new(float.NegativeInfinity, float.NegativeInfinity);

            foreach (Vector3 worldCorner in worldCorners)
            {
                Vector2 localCorner = transform.InverseTransformPoint(worldCorner);
                min = Vector2.Min(min, localCorner);
                max = Vector2.Max(max, localCorner);
            }

            arenaBounds.offset = (min + max) * 0.5f;
            arenaBounds.size = max - min;
            boundsCamera = cameraToUse;
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            Bounds arena = arenaBounds.bounds;
            Bounds obj = other.bounds;

            Vector2 newColliderCenter = obj.center;

            if (obj.min.x > arena.max.x)
                newColliderCenter.x = arena.min.x - obj.extents.x;
            else if (obj.max.x < arena.min.x)
                newColliderCenter.x = arena.max.x + obj.extents.x;

            if (obj.min.y > arena.max.y)
                newColliderCenter.y = arena.min.y - obj.extents.y;
            else if (obj.max.y < arena.min.y)
                newColliderCenter.y = arena.max.y + obj.extents.y;

            Vector2 delta = newColliderCenter - (Vector2)obj.center;
            if (delta == Vector2.zero)
                return;

            // Move the Rigidbody2D root when the collider is on a child object.
            // This preserves the collider's local offset and keeps physics in sync.
            if (other.attachedRigidbody != null)
                other.attachedRigidbody.position += delta;
            else
                other.transform.position += (Vector3)delta;
        }
    }
}
