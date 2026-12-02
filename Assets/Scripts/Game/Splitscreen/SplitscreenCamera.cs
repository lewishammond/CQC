using UnityEngine;

using Game.Player;

namespace CQC.Game.Splitscreen
{
    public partial class SplitscreenCamera : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
            
        public IPlayer Player { get; private set; }

        /// <summary>Cinemachine impulse channel only this player's view listens on (beside the shared one); 0 = none.
        /// Hit shakes go here so they jolt the players involved and nobody else.</summary>
        public int ShakeChannel { get; internal set; }

        public Camera WorldCamera => GetWorldCamera();

        public void SetPlayer(IPlayer player)
        {
            Player = player ?? throw new System.ArgumentNullException(nameof(player));
            
        }

        public virtual void SetShipTarget(Transform ship)
        {
            if (ship == null)
                throw new System.ArgumentNullException(nameof(ship));
        }

        [System.NonSerialized] private bool m_HasBaseLens;
        [System.NonSerialized] private float m_BaseOrthographicSize;
        [System.NonSerialized] private float m_BaseFieldOfView;

        /// <summary>
        /// Presentation-only lens offset for intros and impacts: <paramref name="zoom"/> scales the framing
        /// (above 1 shows more) and <paramref name="dutch"/> rolls the view in degrees. (1, 0) restores the lens.
        /// </summary>
        /// <summary>Jumps straight to the target instead of easing there, e.g. after the ship teleports.</summary>
        public virtual void SnapToTarget()
        {
        }

        public virtual void SetPresentationLens(float zoom, float dutch)
        {
            var camera = GetWorldCamera();
            if (camera == null)
                return;

            if (!m_HasBaseLens)
            {
                m_BaseOrthographicSize = camera.orthographicSize;
                m_BaseFieldOfView = camera.fieldOfView;
                m_HasBaseLens = true;
            }

            if (camera.orthographic)
                camera.orthographicSize = m_BaseOrthographicSize * zoom;
            else
                camera.fieldOfView = Mathf.Clamp(m_BaseFieldOfView * zoom, 1f, 179f);
        }

        private Camera GetWorldCamera()
        {
            // Empty split-screen slots are created at runtime with AddComponent, so there is
            // no serialized camera reference to restore before they are configured.
            if (worldCamera == null)
                worldCamera = GetComponent<Camera>();

            return worldCamera;
        }

        internal void SetViewPort(Rect rect)
        {
            GetWorldCamera().rect = rect;
        }

        internal void UseSkybox()
        {
            GetWorldCamera().clearFlags = CameraClearFlags.Skybox;
        }

        internal void ConfigureEmptySlot()
        {
            var camera = GetWorldCamera();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;
            camera.depth = -1f;
        }
    }
}
