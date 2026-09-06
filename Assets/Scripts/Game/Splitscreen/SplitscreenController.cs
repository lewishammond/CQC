using System;
using CQC.Game.Loading;
using CQC.Game.Splitscreen.Game.Splitscreen;
using UnityEngine;

namespace CQC.Game.Splitscreen
{
    internal enum SplitScreenMode
    {
        TopBottom, //2 Players will have a top/bottom
        LeftRight, //2 Players will have a left/right
    }
    
    public partial class SplitscreenController : MonoBehaviour, IRequiresPlayerCountSetup
    {
        [SerializeField] private SplitScreenMode splitMode;
        [SerializeField] private SplitscreenCameraManager cameraManager;
        [SerializeField] private SplitscreenDivider divider;
        [SerializeField] private SplitScreenCameraRects cameraRects;
        [SerializeField] private SplitScreenPlayerUiManager playerUiManager;
        [SerializeField] private RectTransform miniMapRt;
        [SerializeField, Range(1,8)] private int playerCount;

        private SplitscreenCamera[] cams;
        private SplitscreenCamera emptySlotCamera;
        private Vector2 miniMapRtSize;
        private bool m_HasAwoken;

        private void Awake()
        {
            m_HasAwoken = true;

            if (miniMapRt != null)
                miniMapRtSize = miniMapRt.sizeDelta;

            UpdateCams();
            RegisterSplitScreenDebugMenu();
        }

        public void SetupForPlayers(int count)
        {
            if (count is < 1 or > 8)
                throw new ArgumentOutOfRangeException(nameof(count), count, "Player count must be between 1 and 8.");

            var requiresRefresh = playerCount != count || cams == null || cams.Length != count;
            playerCount = count;

            if (m_HasAwoken && requiresRefresh)
                UpdateCams();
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

            if (TryGetEmptySlotRect(out var emptySlotRect))
            {
                cameraManager.GetCameraForEmptySlot(out emptySlotCamera);
                emptySlotCamera.ConfigureEmptySlot();
                emptySlotCamera.SetViewPort(emptySlotRect);
            }

            ConfigureMiniMapRt(emptySlotRect);
            
            divider.SetupScreenDividers(playerCount, splitMode);
            cameraRects.SetupCameraRects(playerCount, cams, splitMode);
            playerUiManager ??= GetComponent<SplitScreenPlayerUiManager>();
            playerUiManager ??= gameObject.AddComponent<SplitScreenPlayerUiManager>();
            playerUiManager?.SetupPlayerUis(cams);
        }

        private bool TryGetEmptySlotRect(out Rect emptySlotRect)
        {
            if (playerCount <= 2 || playerCount % 2 == 0)
            {
                emptySlotRect = default;
                return false;
            }

            int columns = Mathf.CeilToInt(playerCount / 2f);
            float width = 1f / columns;
            emptySlotRect = new Rect((playerCount % columns) * width, 0f, width, 0.5f);
            return true;
        }

        private void ConfigureMiniMapRt(Rect emptySlotRect)
        {
            if (miniMapRt == null)
                return;

            if (emptySlotRect.size != Vector2.zero)
            {
                miniMapRt.anchorMin = emptySlotRect.position;
                miniMapRt.anchorMax = emptySlotRect.position + emptySlotRect.size;
                miniMapRt.sizeDelta = Vector2.zero;
            }
            else
            {
                miniMapRt.anchorMin = Vector2.one * 0.5f;
                miniMapRt.anchorMax = Vector2.one * 0.5f;
                miniMapRt.sizeDelta = miniMapRtSize;
            }

            miniMapRt.anchoredPosition = Vector2.zero;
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
