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
                Viewport = new float4(viewport.x, viewport.y, viewport.width, viewport.height)
            };
        }
    }
}
