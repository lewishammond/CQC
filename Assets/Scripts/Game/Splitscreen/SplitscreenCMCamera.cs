using Unity.Cinemachine;
using UnityEngine;

namespace CQC.Game.Splitscreen
{
    public class SplitscreenCMCamera : SplitscreenCamera
    {
        [SerializeField] private CinemachineCamera cinemachineCamera;

        internal CinemachineCamera CinemachineCamera => cinemachineCamera;

        internal void SetCinemachineCamera(CinemachineCamera camera)
        {
            cinemachineCamera = camera ?? throw new System.ArgumentNullException(nameof(camera));
        }

        public override void SetShipTarget(Transform ship)
        {
            base.SetShipTarget(ship);

            if (cinemachineCamera == null)
                throw new System.InvalidOperationException($"{name} has no Cinemachine camera.");

            cinemachineCamera.Follow = ship;
            cinemachineCamera.LookAt = ship;
        }
    }
}
