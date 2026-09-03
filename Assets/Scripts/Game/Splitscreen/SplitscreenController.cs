using System;
using CQC.Game.Splitscreen.Game.Splitscreen;
using UnityEngine;

namespace CQC.Game.Splitscreen
{
    internal enum SplitScreenMode
    {
        TopBottom, //2 Players will have a top/bottom
        LeftRight, //2 Players will have a left/right
    }
    
    public partial class SplitscreenController : MonoBehaviour
    {
        [SerializeField] private SplitScreenMode splitMode;
        [SerializeField] private SplitscreenCameraManager cameraManager;
        [SerializeField] private SplitscreenDivider divider;
        [SerializeField] private SplitScreenCameraRects cameraRects;
        [SerializeField] private SplitScreenPlayerUiManager playerUiManager;
        [SerializeField, Range(1,8)] private int playerCount;

        private SplitscreenCamera[] cams;
        private SplitscreenCamera emptySlotCamera;

        private void Awake()
        {
            UpdateCams();
            RegisterSplitScreenDebugMenu();
        }

        private void UpdateCams()
        {
            cameraManager.CreateCameras(playerCount);
            cams = new SplitscreenCamera[playerCount];
            
            for (int i = 0; i < playerCount; i++)
            {
                var didGetCam = cameraManager.GetCameraForPlayer(i, out var camera);

                if (!didGetCam || camera == null)
                    throw new InvalidOperationException($"Unable to create the split-screen camera for player {i}.");

                cams[i] = camera;
                cams[i].UseSkybox();
                ApplySplitScreenDebugCameraAppearance(cams[i], i);
            }

            if (playerCount > 2 && playerCount % 2 != 0)
            {
                int columns = Mathf.CeilToInt(playerCount / 2f);
                float width = 1f / columns;
                cameraManager.GetCameraForEmptySlot(out emptySlotCamera);
                emptySlotCamera.ConfigureEmptySlot();
                emptySlotCamera.SetViewPort(new Rect((playerCount % columns) * width, 0f, width, 0.5f));
            }
            
            divider.SetupScreenDividers(playerCount, splitMode);
            cameraRects.SetupCameraRects(playerCount, cams, splitMode);
            playerUiManager ??= GetComponent<SplitScreenPlayerUiManager>();
            playerUiManager ??= gameObject.AddComponent<SplitScreenPlayerUiManager>();
            playerUiManager?.SetupPlayerUis(cams);
        }

        partial void RegisterSplitScreenDebugMenu();
        partial void ApplySplitScreenDebugCameraAppearance(SplitscreenCamera camera, int playerIndex);

        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            // Defer creation until validation has completed; adding a Camera during
            // OnValidate causes Unity's component notification SendMessage warning.
            CancelInvoke(nameof(UpdateCams));
            Invoke(nameof(UpdateCams), 0f);
        }
    }
}
