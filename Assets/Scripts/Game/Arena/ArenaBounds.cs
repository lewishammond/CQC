using CQC.Game.Background;
using UnityEngine;

namespace CQC.Game.Arena
{
    /// <summary>
    /// The playable area of a level: a circle around this transform on the XY plane. One per level scene. Ships that
    /// leave it start a self-destruct countdown (<see cref="ArenaBoundsEnforcer"/>). Changing the radius resizes the
    /// level's background plane to <see cref="BackgroundExtent"/> times the arena and paints the edge into the sky;
    /// the sky's look doesn't change because its shader works in world space.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public partial class ArenaBounds : MonoBehaviour
    {
        /// <summary>The background plane spans this many arena widths.</summary>
        public const float BackgroundExtent = 3f;

        [SerializeField, Min(1f), Tooltip("Arena radius in world units.")]
        private float radius = 60f;
        [SerializeField, Min(0.5f), Tooltip("Seconds a ship may stay outside before it self-destructs.")]
        private float selfDestructSeconds = 5f;
        [SerializeField, Tooltip("This level's space background. Its plane is resized to fit the arena.")]
        private SpaceBackground background;
        [SerializeField, Tooltip("Shared look and timing of the edge and the leaving warning.")]
        private ArenaBoundsJuice juice;

        /// <summary>Arena radius in world units. Setting it refits the background straight away.</summary>
        public float Radius
        {
            get => radius;
            set
            {
                radius = Mathf.Max(1f, value);
                ApplyToBackground();
            }
        }

        public float SelfDestructSeconds
        {
            get => selfDestructSeconds;
            set => selfDestructSeconds = Mathf.Max(0.5f, value);
        }

        public SpaceBackground Background => background;
        public ArenaBoundsJuice Juice => juice;
        public Vector2 Center => transform.position;

        public bool Contains(Vector2 point) => (point - Center).sqrMagnitude <= radius * radius;

        /// <summary>How far <paramref name="point"/> is past the edge; 0 or less when inside.</summary>
        public float DistanceOutside(Vector2 point) => Vector2.Distance(point, Center) - radius;

        private void OnEnable()
        {
            ApplyToBackground();
        }

        private void OnDisable()
        {
            if (background != null)
                background.SetArena(Center, 0f, default);
        }

        /// <summary>
        /// Uniform local scale that makes a plane mesh <paramref name="meshSize"/> units across span
        /// <see cref="BackgroundExtent"/> arena diameters under a parent of <paramref name="parentScale"/>.
        /// </summary>
        public static float BackgroundLocalScale(float arenaRadius, float meshSize, float parentScale) =>
            arenaRadius * 2f * BackgroundExtent / (Mathf.Max(meshSize, 0.0001f) * Mathf.Max(parentScale, 0.0001f));

        /// <summary>Fits the background plane around the arena and paints the edge into it.</summary>
        public void ApplyToBackground()
        {
            if (background == null)
                return;

            Transform plane = background.transform;
            if (plane.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
            {
                Vector3 meshSize = filter.sharedMesh.bounds.size;
                float parentScale = plane.parent != null ? plane.parent.lossyScale.x : 1f;
                Vector3 scale = Vector3.one * BackgroundLocalScale(radius, Mathf.Max(meshSize.x, meshSize.z), parentScale);
                Vector2 center = Center;
                Vector3 position = new(center.x, center.y, plane.position.z);
                if (plane.localScale != scale || plane.position != position)
                {
                    RecordUndo(plane);
                    plane.localScale = scale;
                    plane.position = position;
                }
            }

            background.SetArena(Center, radius, juice != null ? juice.edge : ArenaEdgeLook.Default);
        }

        partial void RecordUndo(Transform target);
    }
}
