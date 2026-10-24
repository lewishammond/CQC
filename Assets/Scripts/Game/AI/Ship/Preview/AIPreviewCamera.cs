using UnityEngine;

namespace CQC.Game.AI.Ship.Preview
{
    /// <summary>Dev-only: an orthographic camera that keeps both preview ships in frame, zooming smoothly as they move apart.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class AIPreviewCamera : MonoBehaviour
    {
        [SerializeField] private Transform first;
        [SerializeField] private Transform second;

        [Tooltip("Metres of space kept around the two ships.")]
        [SerializeField, Min(0f)] private float padding = 8f;
        [SerializeField, Min(1f)] private float minSize = 12f;
        [SerializeField, Min(1f)] private float maxSize = 60f;
        [Tooltip("Seconds to catch up with the ships. 0 = snap.")]
        [SerializeField, Min(0f)] private float smoothSeconds = 0.25f;

        private Camera m_Camera;
        private Vector3 m_Velocity;
        private float m_SizeVelocity;

        private void Awake() => m_Camera = GetComponent<Camera>();

        private void LateUpdate()
        {
            if (first == null || second == null)
                return;

            Vector2 a = first.position;
            Vector2 b = second.position;
            Vector2 centre = (a + b) * 0.5f;

            // Fit both the height and the width of the gap between them.
            Vector2 half = new Vector2(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y)) * 0.5f;
            float sizeForWidth = (half.x + padding) / Mathf.Max(0.1f, m_Camera.aspect);
            float sizeForHeight = half.y + padding;
            float size = Mathf.Clamp(Mathf.Max(sizeForWidth, sizeForHeight), minSize, maxSize);

            // Unscaled time so the camera still frames the ships while the preview is slowed or paused.
            float deltaTime = Time.unscaledDeltaTime;
            Vector3 goal = new(centre.x, centre.y, transform.position.z);
            transform.position = Vector3.SmoothDamp(transform.position, goal, ref m_Velocity, smoothSeconds,
                Mathf.Infinity, deltaTime);
            m_Camera.orthographicSize = Mathf.SmoothDamp(m_Camera.orthographicSize, size, ref m_SizeVelocity,
                smoothSeconds, Mathf.Infinity, deltaTime);
        }
    }
}
