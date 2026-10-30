using System;
using CQC.Game.Loading;
using CQC.Game.Splitscreen.Game.Splitscreen;
using UnityEngine;

using Game.Player;
using PlayerCapacity = Game.Player.PlayerCount;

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
        [SerializeField, Range(0, PlayerCapacity.MaxSupported)] private int playerCount;

        private SplitscreenCamera[] cams;
        private SplitscreenCamera emptySlotCamera;
        private Vector2 miniMapRtSize;
        private bool m_HasAwoken;
        private bool m_UpdateCamsPending;
        private IPlayer[] m_Players;

        public int PlayerCount => playerCount;
        public event Action<int> PlayerCountChanged;

        private void Awake()
        {
            m_HasAwoken = true;

            if (miniMapRt != null)
                miniMapRtSize = miniMapRt.sizeDelta;

            UpdateCams();
            RegisterSplitScreenDebugMenu();
        }

        private void Start()
        {
            // Setup requested during this scene's own load (e.g. players still joined from the
            // previous match) was deferred because the scene was not loaded yet. It is now.
            if (m_UpdateCamsPending)
                UpdateCams();
        }

        public void SetupForPlayers(int count)
        {
            if (count < 0 || count > PlayerCapacity.Max)
                throw new ArgumentOutOfRangeException(nameof(count), count,
                    $"Player count must be between 0 and {PlayerCapacity.Max} on this platform.");

            var playerCountChanged = playerCount != count;
            var requiresRefresh = playerCountChanged || cams == null || cams.Length != count;
            playerCount = count;

            if (playerCountChanged)
                PlayerCountChanged?.Invoke(playerCount);

            if (m_HasAwoken && requiresRefresh)
                UpdateCams();
        }

        public void SetupForPlayers(System.Collections.Generic.IReadOnlyCollection<IPlayer> players)
        {
            if (players == null)
                throw new ArgumentNullException(nameof(players));

            m_Players = new IPlayer[players.Count];
            var playerIndex = 0;
            foreach (var player in players)
                m_Players[playerIndex++] = player;

            DebugSplitScreenViewsConfigured(m_Players.Length);
            SetupForPlayers(m_Players.Length);

            if (m_HasAwoken && cams != null && cams.Length == m_Players.Length)
                SetPlayersForViews();
        }

        /// <summary>
        /// Removes the player at a zero-based split-screen index and rebuilds the remaining views.
        /// Rebuilding releases the removed player's camera and HUD, then compacts the remaining
        /// players into the available split-screen slots.
        /// </summary>
        public void RemovePlayerAtIndex(int playerIndex)
        {
            if (m_Players == null)
                throw new InvalidOperationException("Split-screen players have not been configured.");

            if (playerIndex < 0 || playerIndex >= m_Players.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), playerIndex,
                    $"Player index must be between 0 and {m_Players.Length - 1}.");
            }

            var remainingPlayers = new IPlayer[m_Players.Length - 1];
            Array.Copy(m_Players, 0, remainingPlayers, 0, playerIndex);
            Array.Copy(m_Players, playerIndex + 1, remainingPlayers, playerIndex,
                m_Players.Length - playerIndex - 1);

            m_Players = remainingPlayers;
            SetupForPlayers(m_Players.Length);
        }

        public bool GetCameraForPlayer<T>(IPlayer player, out T camera) where T : SplitscreenCamera
        {
            if (player != null && cams != null)
            {
                foreach (var splitScreenCamera in cams)
                {
                    if (splitScreenCamera is T typedCamera && Equals(typedCamera.Player, player))
                    {
                        camera = typedCamera;
                        DebugSplitScreenCameraFound(camera, player);
                        return true;
                    }
                }
            }

            camera = null;
            DebugSplitScreenCameraMissing(player);
            return false;
        }

        public bool GetUIForPlayer<T>(IPlayer player, out T playerUi) where T : SplitscreenPlayerUI
        {
            if (playerUiManager != null)
                return playerUiManager.GetUIForPlayer(player, out playerUi);

            playerUi = null;
            return false;
        }

        public bool GetUIByIndex<T>(int playerIndex, out T playerUi) where T : SplitscreenPlayerUI
        {
            if (playerUiManager != null)
                return playerUiManager.GetUIByIndex(playerIndex, out playerUi);

            playerUi = null;
            return false;
        }

        private void UpdateCams()
        {
            // A controller from a scene that is being unloaded can remain discoverable until
            // Unity completes destruction at the end of the frame. It no longer owns a valid
            // destination scene, so it must not create runtime cameras. The same check is false
            // during Awake/OnEnable of a scene that is still loading, so Start retries then.
            if (!gameObject.scene.IsValid() || !gameObject.scene.isLoaded)
            {
                m_UpdateCamsPending = true;
                return;
            }

            m_UpdateCamsPending = false;
            cameraManager.CreateCameras(playerCount);
            cams = new SplitscreenCamera[playerCount];

            if (playerCount == 0)
            {
                divider.SetupScreenDividers(playerCount, splitMode);
                playerUiManager ??= GetComponent<SplitScreenPlayerUiManager>();
                playerUiManager?.SetupPlayerUis(cams, m_Players);
                ConfigureMiniMapRt(default);
                return;
            }
            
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
            playerUiManager?.SetupPlayerUis(cams, m_Players);
            SetPlayersForViews();
        }

        private void SetPlayersForViews()
        {
            if (m_Players == null || m_Players.Length != cams.Length)
                return;

            for (var playerIndex = 0; playerIndex < m_Players.Length; playerIndex++)
            {
                DebugSplitScreenCameraAssociating(cams[playerIndex], m_Players[playerIndex]);
                cams[playerIndex].SetPlayer(m_Players[playerIndex]);
            }

            playerUiManager?.SetPlayers(m_Players);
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
        partial void DebugSplitScreenViewsConfigured(int playerCount);
        partial void DebugSplitScreenCameraAssociating(SplitscreenCamera camera, IPlayer player);
        partial void DebugSplitScreenCameraFound(SplitscreenCamera camera, IPlayer player);
        partial void DebugSplitScreenCameraMissing(IPlayer player);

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
