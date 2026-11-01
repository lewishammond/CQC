using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Audio
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class SplitScreenAudioListener2D : MonoBehaviour
    {
        [SerializeField] private Camera listenerCamera;

        private void Awake()
        {
            if (listenerCamera == null)
                listenerCamera = GetComponent<Camera>();
        }

        private void OnEnable()
        {
            if (listenerCamera == null)
                listenerCamera = GetComponent<Camera>();
            SplitScreenAudioSystem.RegisterListener(this);
        }

        private void OnDisable()
        {
            SplitScreenAudioSystem.UnregisterListener(this);
        }

        internal SplitScreenAudioListenerData CreateSnapshot()
        {
            var position = transform.position;
            var right = transform.right;
            var viewport = listenerCamera != null ? listenerCamera.rect : new Rect(0f, 0f, 1f, 1f);
            return new SplitScreenAudioListenerData
            {
                Position = new float2(position.x, position.y),
                Right = new float2(right.x, right.y),
                Viewport = new float4(viewport.x, viewport.y, viewport.width, viewport.height),
                HalfWidth = VisibleHalfWidth(position)
            };
        }

        /// <summary>
        /// Half the world width this camera shows on the play plane (z = 0), so a sound at the
        /// edge of this player's screen pans to the edge of their screen.
        /// </summary>
        private float VisibleHalfWidth(Vector3 position)
        {
            if (listenerCamera == null)
                return 0f;
            var halfHeight = listenerCamera.orthographic
                ? listenerCamera.orthographicSize
                : Mathf.Abs(position.z) * Mathf.Tan(0.5f * listenerCamera.fieldOfView * Mathf.Deg2Rad);
            return Mathf.Max(0f, halfHeight * listenerCamera.aspect);
        }
    }
}
