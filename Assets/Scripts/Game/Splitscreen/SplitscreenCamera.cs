using UnityEngine;

using Game.Player;

using Unity.Cinemachine;

namespace CQC.Game.Splitscreen
{
    public partial class SplitscreenCamera : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private CinemachineCamera cinemachineCamera;
            
        public IPlayer Player { get; private set; }

        internal Camera WorldCamera => GetWorldCamera();
        internal CinemachineCamera CinemachineCamera => cinemachineCamera;

        public void SetPlayer(IPlayer player)
        {
            Player = player ?? throw new System.ArgumentNullException(nameof(player));
            
        }

        internal void SetCinemachineCamera(CinemachineCamera camera)
        {
            cinemachineCamera = camera ?? throw new System.ArgumentNullException(nameof(camera));
        }

        public void SetShipTarget(Transform ship)
        {
            if (ship == null)
                throw new System.ArgumentNullException(nameof(ship));
            if (cinemachineCamera == null)
                throw new System.InvalidOperationException($"{name} has no Cinemachine camera.");

            cinemachineCamera.Follow = ship;
            cinemachineCamera.LookAt = ship;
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
