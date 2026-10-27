using UnityEngine;

namespace CQC.Game.PostFx
{
    /// <summary>
    /// Per-camera lens warp and VHS scan effect. Put it on a camera and set <see cref="Weight"/>; the
    /// <see cref="VhsWarpRendererFeature"/> on the camera's renderer draws it. At weight 0 nothing is drawn.
    /// Each split-screen camera has its own, so one player's effect never shows in another's view.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class VhsWarpEffect : MonoBehaviour
    {
        private float m_Weight;

        /// <summary>0 is off, 1 is the full look from <see cref="Settings"/>.</summary>
        public float Weight
        {
            get => m_Weight;
            set => m_Weight = Mathf.Clamp01(value);
        }

        public VhsWarpSettings Settings { get; set; } = VhsWarpSettings.Default;

        /// <summary>Keeps the static and wobble different in each player's view.</summary>
        public float Seed { get; private set; }

        public bool IsVisible => isActiveAndEnabled && m_Weight > 0.0001f;

        private void Awake()
        {
            Seed = Random.value * 100f;
        }
    }
}
