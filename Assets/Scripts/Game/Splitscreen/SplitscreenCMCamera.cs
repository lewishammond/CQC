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

        [System.NonSerialized] private bool m_HasBaseCinemachineLens;
        [System.NonSerialized] private LensSettings m_BaseCinemachineLens;

        public override void SnapToTarget()
        {
            if (cinemachineCamera != null)
                cinemachineCamera.PreviousStateIsValid = false;
        }

        public override void SetPresentationLens(float zoom, float dutch)
        {
            if (cinemachineCamera == null)
            {
                base.SetPresentationLens(zoom, dutch);
                return;
            }

            if (!m_HasBaseCinemachineLens)
            {
                m_BaseCinemachineLens = cinemachineCamera.Lens;
                m_HasBaseCinemachineLens = true;
            }

            var lens = m_BaseCinemachineLens;
            lens.OrthographicSize = m_BaseCinemachineLens.OrthographicSize * zoom;
            lens.FieldOfView = Mathf.Clamp(m_BaseCinemachineLens.FieldOfView * zoom, 1f, 179f);
            lens.Dutch = m_BaseCinemachineLens.Dutch + dutch;
            cinemachineCamera.Lens = lens;
        }
    }
}
