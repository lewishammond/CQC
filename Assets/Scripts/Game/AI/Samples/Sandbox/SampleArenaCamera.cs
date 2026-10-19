using UnityEngine;

namespace CQC.Game.AI.Samples
{
    /// <summary>Keeps every ship in the sandbox in view (orthographic camera).</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SampleArenaCamera : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float minSize = 15f;
        [SerializeField, Min(0f)] private float padding = 6f;
        [SerializeField, Min(0.01f)] private float smoothTime = 0.4f;

        private Camera view;
        private Vector3 velocity;
        private float sizeVelocity;

        private void Awake() => view = GetComponent<Camera>();

        private void LateUpdate()
        {
            var agents = BotWorld.Current.Agents;
            if (agents.Length == 0)
                return;
            var min = agents[0].Position;
            var max = min;
            foreach (var agent in agents) {
                min = Vector2.Min(min, agent.Position);
                max = Vector2.Max(max, agent.Position);
            }
            var centre = (min + max) * 0.5f;
            var extent = (max - min) * 0.5f + Vector2.one * padding;
            float size = Mathf.Max(minSize, extent.y, extent.x / Mathf.Max(0.1f, view.aspect));

            var target = new Vector3(centre.x, centre.y, transform.position.z);
            transform.position = Vector3.SmoothDamp(transform.position, target, ref velocity, smoothTime);
            view.orthographicSize = Mathf.SmoothDamp(view.orthographicSize, size, ref sizeVelocity, smoothTime);
        }
    }
}
