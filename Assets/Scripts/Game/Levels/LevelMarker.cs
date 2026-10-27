using CQC.Game.Maps;
using UnityEngine;

namespace CQC.Game.Levels
{
    /// <summary>
    /// A point or circular area a game mode looks for in the level, e.g. the King of the Hill zone. The mode finds
    /// markers through <see cref="LevelRoot.GetMarkers"/>; what a marker means is up to the mode.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("CQC/Level/Level Marker")]
    public partial class LevelMarker : MonoBehaviour
    {
        [SerializeField, Tooltip("What this marker is for. Game modes list the roles they need.")]
        private LevelMarkerRole role;
        [SerializeField, Min(0.1f), Tooltip("Size of the marked area in world units. One ship is about 1.3 units.")]
        private float radius = 6f;
        [SerializeField, Min(0), Tooltip("Orders or groups markers of the same role: checkpoint order, flag team, zone rotation.")]
        private int index;

        public LevelMarkerRole Role
        {
            get => role;
            set => role = value;
        }

        public float Radius
        {
            get => radius;
            set => radius = Mathf.Max(0.1f, value);
        }

        public int Index
        {
            get => index;
            set => index = Mathf.Max(0, value);
        }

        public Vector2 Position => transform.position;

        public bool Contains(Vector2 point) => (point - Position).sqrMagnitude <= radius * radius;
    }
}
