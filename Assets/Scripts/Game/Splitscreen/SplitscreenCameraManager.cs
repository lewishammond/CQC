using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;

namespace CQC.Game.Splitscreen.Game.Splitscreen
{
    public class SplitscreenCameraManager : MonoBehaviour
    {
        [SerializeField] private GameObject cameraPrefab;
        [SerializeField] private bool useCinemachine = true;
        [SerializeField] private GameObject cinemachineCameraPrefab;

        private SplitscreenCamera[] m_Cameras;
        private SplitscreenCamera m_EmptyCamera;

        public void CreateCameras(int count)
        {
            if (m_Cameras != null)
                ClearCameras();

            var destinationScene = GetDestinationScene();
            m_Cameras = new SplitscreenCamera[count];

            for (int i = 0; i < count; i++)
            {
                var cameraObject = Instantiate(cameraPrefab);
                SceneManager.MoveGameObjectToScene(cameraObject, destinationScene);
                cameraObject.name = $"SplitScreen Camera {i}";
                m_Cameras[i] = cameraObject.GetComponent<SplitscreenCamera>();

                if (useCinemachine)
                    CreateCinemachineCamera(cameraObject, m_Cameras[i], i, destinationScene);
            }
        }

        private void CreateCinemachineCamera(
            GameObject cameraObject,
            SplitscreenCamera splitScreenCamera,
            int playerIndex,
            Scene destinationScene)
        {
            if (splitScreenCamera is not SplitscreenCMCamera cinemachineSplitScreenCamera)
            {
                throw new System.InvalidOperationException(
                    "The split-screen camera prefab must use SplitscreenCMCamera when Cinemachine is enabled.");
            }

            if (cinemachineCameraPrefab == null)
                throw new System.InvalidOperationException("A Player Cinemachine Camera prefab is required when Cinemachine is enabled.");

            var cinemachineObject = Instantiate(cinemachineCameraPrefab);
            SceneManager.MoveGameObjectToScene(cinemachineObject, destinationScene);
            cinemachineObject.name = $"Player {playerIndex} Cinemachine Camera";
            var cinemachineCamera = cinemachineObject.GetComponent<CinemachineCamera>();
            if (cinemachineCamera == null)
                throw new System.InvalidOperationException("The Cinemachine camera prefab has no CinemachineCamera component.");

            ConfigureCinemachineChannel(cameraObject, cinemachineCamera, playerIndex);
            cinemachineSplitScreenCamera.SetCinemachineCamera(cinemachineCamera);
        }

        private static void ConfigureCinemachineChannel(
            GameObject cameraObject,
            CinemachineCamera cinemachineCamera,
            int playerIndex)
        {
            // Cinemachine Brains discover virtual cameras globally.  Give each split-screen
            // output camera its own channel so it can only select its matching player camera.
            var channel = (OutputChannels)(1 << playerIndex);
            cinemachineCamera.OutputChannel = channel;

            var brain = cameraObject.GetComponentInChildren<CinemachineBrain>(true);
            if (brain == null)
                throw new System.InvalidOperationException("The split-screen camera prefab has no CinemachineBrain component.");

            brain.ChannelMask = channel;
        }

        public bool GetCameraForPlayer(int playerIndex, out SplitscreenCamera camera)
        {
            if (playerIndex < 0 || playerIndex >= m_Cameras.Length)
            {
                camera = null;
                return false;
            }

            camera = m_Cameras[playerIndex];
            return true;
        }

        public void GetCameraForEmptySlot(out SplitscreenCamera camera)
        {
            if (m_EmptyCamera == null)
            {
                var destinationScene = GetDestinationScene();
                var cameraObject = new GameObject("Camera (Empty)", typeof(Camera), typeof(SplitscreenCamera));
                SceneManager.MoveGameObjectToScene(cameraObject, destinationScene);
                m_EmptyCamera = cameraObject.GetComponent<SplitscreenCamera>();
            }

            camera = m_EmptyCamera;
        }

        private Scene GetDestinationScene()
        {
            var destinationScene = gameObject.scene;
            if (!destinationScene.IsValid() || !destinationScene.isLoaded)
            {
                throw new System.InvalidOperationException(
                    "Split-screen cameras can only be created after their controller's scene is loaded.");
            }

            return destinationScene;
        }

        public void ClearCameras()
        {
            for (var index = 0; index < m_Cameras.Length; index++)
            {
                var cam = m_Cameras[index];
                if (cam != null)
                {
                    if (cam is SplitscreenCMCamera cinemachineCamera && cinemachineCamera.CinemachineCamera != null)
                        Destroy(cinemachineCamera.CinemachineCamera.gameObject);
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
