using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;

using PlayerCapacity = Game.Player.PlayerCount;

namespace CQC.Game.Splitscreen.Game.Splitscreen
{
    public class SplitscreenCameraManager : MonoBehaviour
    {
        [SerializeField] private GameObject cameraPrefab;
        [SerializeField] private bool useCinemachine = true;
        [SerializeField] private GameObject cinemachineCameraPrefab;

        [Tooltip("Cameras to build the first time cameras are requested. Creating a Camera (and its " +
                 "Cinemachine camera) is expensive, so pre-spawning every supported slot keeps joining " +
                 "a player free of an instantiation spike.")]
        [SerializeField, Range(0, PlayerCapacity.MaxSupported)]
        private int prewarmCount = PlayerCapacity.MaxSupported;

        // Cameras are pooled rather than recreated: a join or leave only toggles which pooled
        // cameras are active, so no Camera is instantiated or destroyed mid-session.
        private readonly List<SplitscreenCamera> m_Pool = new();
        private SplitscreenCamera m_EmptyCamera;
        private int m_ActiveCount;
        private bool m_HasPrewarmed;

        private void Start()
        {
            // Building the pool here keeps camera creation off the join path: Start runs before any
            // LateUpdate, so a join finds the cameras it needs already built.
            BeginPrewarm();
        }

        /// <summary>
        /// Fills the pool one camera per frame. A Camera (with its Cinemachine camera) costs a couple
        /// of milliseconds to instantiate, so building them in one call would only move the spike from
        /// the join to the scene's first frame.
        /// </summary>
        private void BeginPrewarm()
        {
            // Edit Mode has no coroutines and no frames to spread the work over.
            if (m_HasPrewarmed || prewarmCount <= 0 || !Application.isPlaying)
                return;

            m_HasPrewarmed = true;
            StartCoroutine(PrewarmOverFrames());
        }

        private IEnumerator PrewarmOverFrames()
        {
            while (m_Pool.Count < prewarmCount)
            {
                GrowPool(m_Pool.Count + 1);
                yield return null;
            }
        }

        public void CreateCameras(int count)
        {
            BeginPrewarm();
            GrowPool(count);

            for (var index = 0; index < m_Pool.Count; index++)
                SetCameraActive(m_Pool[index], index < count);

            // An odd player count re-enables this through GetCameraForEmptySlot. Hiding it here keeps
            // a pooled empty slot from rendering over a layout that no longer has a spare viewport.
            SetCameraActive(m_EmptyCamera, false);

            m_ActiveCount = count;
        }

        private void GrowPool(int count)
        {
            if (count <= m_Pool.Count)
                return;

            var destinationScene = GetDestinationScene();

            for (var index = m_Pool.Count; index < count; index++)
            {
                var cameraObject = Instantiate(cameraPrefab);
                cameraObject.SetActive(false);
                SceneManager.MoveGameObjectToScene(cameraObject, destinationScene);
                cameraObject.name = $"SplitScreen Camera {index}";
                var camera = cameraObject.GetComponent<SplitscreenCamera>();
                m_Pool.Add(camera);

                if (useCinemachine)
                    CreateCinemachineCamera(cameraObject, camera, index, destinationScene);
            }
        }

        private static void SetCameraActive(SplitscreenCamera camera, bool active)
        {
            if (camera == null)
                return;

            if (camera.gameObject.activeSelf != active)
                camera.gameObject.SetActive(active);

            if (camera is SplitscreenCMCamera cinemachineSplitScreenCamera &&
                cinemachineSplitScreenCamera.CinemachineCamera != null)
            {
                var cinemachineObject = cinemachineSplitScreenCamera.CinemachineCamera.gameObject;
                if (cinemachineObject.activeSelf != active)
                    cinemachineObject.SetActive(active);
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
            cinemachineObject.SetActive(false);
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

            // Impulse channel bit 0 is shared (deaths, blasts); each player also gets a private bit for hits on them.
            if (cinemachineCamera.TryGetComponent(out CinemachineImpulseListener listener))
            {
                int shakeChannel = 1 << (playerIndex + 1);
                listener.ChannelMask |= shakeChannel;
                var splitscreenCamera = cameraObject.GetComponentInChildren<SplitscreenCamera>(true);
                if (splitscreenCamera != null)
                    splitscreenCamera.ShakeChannel = shakeChannel;
            }
        }

        public bool GetCameraForPlayer(int playerIndex, out SplitscreenCamera camera)
        {
            if (playerIndex < 0 || playerIndex >= m_ActiveCount || playerIndex >= m_Pool.Count)
            {
                camera = null;
                return false;
            }

            camera = m_Pool[playerIndex];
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

            SetCameraActive(m_EmptyCamera, true);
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
            foreach (var camera in m_Pool)
            {
                if (camera == null)
                    continue;

                if (camera is SplitscreenCMCamera cinemachineCamera && cinemachineCamera.CinemachineCamera != null)
                    Destroy(cinemachineCamera.CinemachineCamera.gameObject);
                Destroy(camera.gameObject);
            }

            m_Pool.Clear();
            m_ActiveCount = 0;
            m_HasPrewarmed = false;

            if (m_EmptyCamera != null)
            {
                Destroy(m_EmptyCamera.gameObject);
                m_EmptyCamera = null;
            }
        }
    }
}
