using CQC.Game.Splitscreen;
using CQC.Game.Splitscreen.Game.Splitscreen;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    public sealed class JoinMenuEmptySlotPanel : MonoBehaviour
    {
        [SerializeField] private SplitscreenController splitscreen;
        [SerializeField] private SplitscreenCameraManager cameraManager;
        [SerializeField] private Canvas panel;
        private bool refreshGraphicsNextFrame;

        private void OnEnable()
        {
            if (splitscreen == null || panel == null)
                return;

            splitscreen.PlayerCountChanged += Refresh;
            Refresh(splitscreen.PlayerCount);
        }

        private void OnDisable()
        {
            if (splitscreen != null)
                splitscreen.PlayerCountChanged -= Refresh;
            refreshGraphicsNextFrame = false;
        }

        private void LateUpdate()
        {
            if (panel == null || cameraManager == null || !panel.gameObject.activeSelf)
                return;

            // The count event fires before SplitscreenController rebuilds its cameras.
            cameraManager.GetCameraForEmptySlot(out var emptyCamera);
            bool cameraChanged = panel.worldCamera != emptyCamera.WorldCamera;
            if (panel.worldCamera != emptyCamera.WorldCamera)
                panel.worldCamera = emptyCamera.WorldCamera;
            if (panel.renderMode != RenderMode.ScreenSpaceCamera)
            {
                panel.renderMode = RenderMode.ScreenSpaceCamera;
                cameraChanged = true;
            }

            // The empty camera normally culls every layer. Render only this panel's UI layer.
            int uiMask = 1 << panel.gameObject.layer;
            if (emptyCamera.WorldCamera.cullingMask != uiMask)
            {
                emptyCamera.WorldCamera.cullingMask = uiMask;
                cameraChanged = true;
            }

            if (cameraChanged)
            {
                refreshGraphicsNextFrame = true;
                return;
            }

            if (refreshGraphicsNextFrame)
            {
                refreshGraphicsNextFrame = false;
                // Re-register after the camera canvas has rendered once with its new layer mask.
                foreach (Transform child in panel.GetComponentsInChildren<Transform>(true))
                {
                    int layer = child.gameObject.layer;
                    child.gameObject.layer = layer == 0 ? 1 : 0;
                    child.gameObject.layer = layer;
                }
            }
        }

        private void Refresh(int playerCount)
        {
            bool hasEmptySlot = playerCount < PlayerCount.Max && playerCount is 3 or 5 or 7;
            panel.gameObject.SetActive(hasEmptySlot);
        }
    }
}
