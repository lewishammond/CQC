using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;

namespace CQC.Game.Splitscreen.Game.Splitscreen
{
    public class SplitscreenCameraManager : MonoBehaviour
    {
        [SerializeField] private GameObject cameraPrefab;
        [SerializeField] private GameObject cinemachineCameraPrefab;

        private SplitscreenCamera[] m_Cameras;
        private SplitscreenCamera m_EmptyCamera;

        public void CreateCameras(int count)
        {
            if (m_Cameras != null)
                ClearCameras();

            m_Cameras = new SplitscreenCamera[count];

            for (int i = 0; i < count; i++)
            {
                var cameraObject = Instantiate(cameraPrefab);
                SceneManager.MoveGameObjectToScene(cameraObject, gameObject.scene);
                cameraObject.name = $"SplitScreen Camera {i}";
                m_Cameras[i] = cameraObject.GetComponent<SplitscreenCamera>();

                if (cinemachineCameraPrefab == null)
                    throw new System.InvalidOperationException("A Player Cinemachine Camera prefab is required.");

                var cinemachineObject = Instantiate(cinemachineCameraPrefab);
                SceneManager.MoveGameObjectToScene(cinemachineObject, gameObject.scene);
                cinemachineObject.name = $"Player {i} Cinemachine Camera";
                var cinemachineCamera = cinemachineObject.GetComponent<CinemachineCamera>();
                if (cinemachineCamera == null)
                    throw new System.InvalidOperationException("The Cinemachine camera prefab has no CinemachineCamera component.");

                m_Cameras[i].SetCinemachineCamera(cinemachineCamera);
            }
        }

        public bool GetCameraForPlayer(int playerId, out SplitscreenCamera camera)
        {
            if (playerId < 0 || playerId >= m_Cameras.Length)
            {
                camera = null;
                return false;
            }

            camera = m_Cameras[playerId];
            return true;
        }

        public void GetCameraForEmptySlot(out SplitscreenCamera camera)
        {
            if (m_EmptyCamera == null)
            {
                var cameraObject = new GameObject("Camera (Empty)", typeof(Camera), typeof(SplitscreenCamera));
                SceneManager.MoveGameObjectToScene(cameraObject, gameObject.scene);
                m_EmptyCamera = cameraObject.GetComponent<SplitscreenCamera>();
            }

            camera = m_EmptyCamera;
        }

        public void ClearCameras()
        {
            for (var index = 0; index < m_Cameras.Length; index++)
            {
                var cam = m_Cameras[index];
                if (cam != null)
                {
                    if (cam.CinemachineCamera != null)
                        Destroy(cam.CinemachineCamera.gameObject);
                    Destroy(cam.gameObject);
                }
                m_Cameras[index] = null;
            }

            if (m_EmptyCamera != null)
            {
                Destroy(m_EmptyCamera.gameObject);
                m_EmptyCamera = null;
            }
        }
    }
}
