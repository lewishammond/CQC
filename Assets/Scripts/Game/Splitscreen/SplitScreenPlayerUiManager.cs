using CQC.Game.DebugMenu;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

using Game.Player;

namespace CQC.Game.Splitscreen
{
    /// <summary>
    /// Creates one HUD instance for each split-screen viewport.  The HUDs remain on an overlay canvas,
    /// but their roots are anchored to the same normalized rectangles as the world cameras.
    /// </summary>
    public class SplitScreenPlayerUiManager : MonoBehaviour, IRequiresUIFlagsSetup
    {
        [System.Serializable]
        public struct HudPadding
        {
            [Min(0f)] public float left;
            [Min(0f)] public float right;
            [Min(0f)] public float up;
            [Min(0f)] public float down;

            public HudPadding(float left, float right, float up, float down)
            {
                this.left = left;
                this.right = right;
                this.up = up;
                this.down = down;
            }
        }

        [System.Serializable]
        public class PlayerHudPaddingOverride
        {
            [Range(1, 8)] public int playerCount = 1;
            [Min(1)] public int playerId = 1;
            public HudPadding padding;
        }

        [System.Serializable]
        public class PlayerCountHudPaddingOverride
        {
            [Range(1, 8)] public int playerCount = 1;
            public HudPadding padding;
        }

        private static readonly Vector2 UiReferenceResolution = new(1920f, 1080f);

        [SerializeField] private RectTransform playerUiTemplate;

        [Header("Live HUD Scale by Player Count")]
        [Tooltip("A player-count-to-scale dictionary. Change its values in Play Mode to update existing HUDs immediately.")]
        [DictionaryDisplay(keyLabel = "Player count", valueLabel = "HUD scale", keyColumnFraction = 0.5f)]
        [SerializeField] private Dictionary<int, float> hudScaleByPlayerCount = CreateDefaultHudScaleDictionary();

        [Header("Player-count HUD Padding Overrides")]
        [Tooltip("Overrides the prefab's authored SafeArea layout for a specific player count. With no matching entry, the layout is unchanged.")]
        [SerializeField] private List<PlayerCountHudPaddingOverride> hudPaddingByPlayerCount = new();

        [Header("Player-specific HUD Padding Overrides")]
        [Tooltip("Overrides the player-count padding for a specific player count and one-based player ID. Use the custom inspector to manage these entries.")]
        [SerializeField] private List<PlayerHudPaddingOverride> hudPaddingByPlayerId = new();

        private readonly List<RectTransform> m_PlayerUiRoots = new();
        private IGameModeDescription.UIFlags m_UIFlags;
        private bool m_HasUIFlags;

        public virtual void SetupForUIFlags(IGameModeDescription.UIFlags flags)
        {
            m_UIFlags = flags;
            m_HasUIFlags = true;
            ApplyUIFlags();
            OnUIFlagsChanged();
        }

        protected virtual void OnUIFlagsChanged()
        {
        }

        protected void ApplyCurrentUIFlagsTo(GameObject playerUiRoot)
        {
            if (m_HasUIFlags)
                SetupUIFlags(playerUiRoot);
        }

        protected internal virtual void SetupPlayerUis(SplitscreenCamera[] cameras, IReadOnlyList<IPlayer> players)
        {
            if (players != null && players.Count != cameras.Length)
                throw new System.ArgumentException("Each split-screen camera must have a player.", nameof(players));

            ClearPlayerUis();
            ClearStalePlayerUis();

            if (cameras.Length == 0)
                return;

            if (playerUiTemplate == null)
            {
                Debug.LogWarning("Split-screen UI needs a dedicated player UI prefab assigned.", this);
                return;
            }

            for (var playerIndex = 0; playerIndex < cameras.Length; playerIndex++)
            {
                var playerUi = Instantiate(playerUiTemplate);
                SceneManager.MoveGameObjectToScene(playerUi.gameObject, gameObject.scene);
                playerUi.name = $"Player {playerIndex + 1} HUD";
                var playerCanvas = playerUi.GetComponent<Canvas>();

                if (playerCanvas == null)
                {
                    Debug.LogWarning("The split-screen UI prefab needs a Canvas on its root.", playerUi);
                    Destroy(playerUi.gameObject);
                    continue;
                }

                playerCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                playerCanvas.worldCamera = cameras[playerIndex].WorldCamera;
                playerCanvas.planeDistance = 1f;
                ConfigureHudLayout(playerUi, cameras.Length, playerIndex + 1);
                var playerUiRect = playerUi.GetComponent<SplitscreenPlayerUI>();
                playerUiRect ??= playerUi.gameObject.AddComponent<DefaultSplitscreenPlayerUI>();

                if (players != null)
                {
#if CQC_DEBUG_ALLOW_SPLITCAM_DEBUG && EXT_DEBUG_ENABLE
                    extDebug.Notifications.DN.Notify($"{DebugNotify.SplitScreen}associating HUD '{playerUi.name}' with player {players[playerIndex].PlayerID}.", DebugNotify.Detail);
#endif
                    if (playerUiRect is IPlayerJoinUISetup playerJoinUi)
                        playerJoinUi.Setup(cameras[playerIndex], players[playerIndex]);
                    else
                        playerUiRect.SetPlayer(players[playerIndex]);
                }

                m_PlayerUiRoots.Add(playerUi);

                if (m_HasUIFlags)
                    SetupUIFlags(playerUi.gameObject);
            }
        }

        protected internal virtual void SetPlayers(IReadOnlyList<IPlayer> players)
        {
            if (players == null)
                throw new System.ArgumentException("Each split-screen HUD must have a player.", nameof(players));

            if (m_PlayerUiRoots.Count == 0)
                return;

            if (players.Count != m_PlayerUiRoots.Count)
                throw new System.ArgumentException("Each split-screen HUD must have a player.", nameof(players));

            for (var playerIndex = 0; playerIndex < m_PlayerUiRoots.Count; playerIndex++)
            {
                var playerUiRoot = m_PlayerUiRoots[playerIndex];
                if (playerUiRoot == null)
                    continue;

                var playerUiRect = playerUiRoot.GetComponent<SplitscreenPlayerUI>();
                playerUiRect ??= playerUiRoot.gameObject.AddComponent<DefaultSplitscreenPlayerUI>();
#if CQC_DEBUG_ALLOW_SPLITCAM_DEBUG && EXT_DEBUG_ENABLE
                extDebug.Notifications.DN.Notify($"{DebugNotify.SplitScreen}updating HUD '{playerUiRoot.name}' for player {players[playerIndex].PlayerID}.", DebugNotify.Detail);
#endif
                playerUiRect.SetPlayer(players[playerIndex]);
            }
        }

        protected internal virtual bool GetUIForPlayer<T>(IPlayer player, out T playerUi) where T : SplitscreenPlayerUI
        {
            if (player != null)
            {
                foreach (var playerUiRoot in m_PlayerUiRoots)
                {
                    if (playerUiRoot == null)
                        continue;

                    var playerUiComponent = playerUiRoot.GetComponent<T>();
                    if (playerUiComponent != null && Equals(playerUiComponent.Player, player))
                    {
                        playerUi = playerUiComponent;
                        return true;
                    }
                }
            }

            playerUi = null;
            return false;
        }

        protected internal virtual bool GetUIByIndex<T>(int playerIndex, out T playerUi) where T : SplitscreenPlayerUI
        {
            if (playerIndex >= 0 && playerIndex < m_PlayerUiRoots.Count)
            {
                var playerUiRoot = m_PlayerUiRoots[playerIndex];
                if (playerUiRoot != null && playerUiRoot.TryGetComponent(out T typedPlayerUi))
                {
                    playerUi = typedPlayerUi;
                    return true;
                }
            }

            playerUi = null;
            return false;
        }

        private void ApplyUIFlags()
        {
            foreach (var playerUiRoot in m_PlayerUiRoots)
            {
                if (playerUiRoot != null)
                    SetupUIFlags(playerUiRoot.gameObject);
            }
        }

        private void SetupUIFlags(GameObject playerUiRoot)
        {
            var behaviours = new List<MonoBehaviour>();
            playerUiRoot.GetComponentsInChildren(includeInactive: true, behaviours);

            foreach (var behaviour in behaviours)
            {
                if (behaviour is IRequiresUIFlagsSetup uiFlagsSetup)
                    uiFlagsSetup.SetupForUIFlags(m_UIFlags);
            }
        }

        protected virtual void OnValidate()
        {
            hudScaleByPlayerCount ??= CreateDefaultHudScaleDictionary();
            hudPaddingByPlayerCount ??= new List<PlayerCountHudPaddingOverride>();
            hudPaddingByPlayerId ??= new List<PlayerHudPaddingOverride>();

            if (Application.isPlaying)
                ApplyLiveHudSettings();
        }

        protected virtual void OnDestroy()
        {
            ClearPlayerUis();
        }

        private void ClearPlayerUis()
        {
            foreach (var playerUiRoot in m_PlayerUiRoots)
            {
                if (playerUiRoot != null)
                    DestroyPlayerUi(playerUiRoot.gameObject);
            }

            m_PlayerUiRoots.Clear();
        }

        private static void ClearStalePlayerUis()
        {
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
            {
                if (canvas.transform.parent == null &&
                    canvas.name.StartsWith("Player ") &&
                    canvas.name.EndsWith(" HUD"))
                {
                    DestroyPlayerUi(canvas.gameObject);
                }
            }
        }

        private static void DestroyPlayerUi(GameObject playerUi)
        {
            // Disable before destruction so a repeated setup cannot show stale HUDs for one frame.
            playerUi.SetActive(false);

            if (Application.isPlaying)
                Destroy(playerUi);
            else
                DestroyImmediate(playerUi);
        }

        private void ApplyLiveHudSettings()
        {
            var playerCount = m_PlayerUiRoots.Count;
            for (var playerIndex = 0; playerIndex < m_PlayerUiRoots.Count; playerIndex++)
            {
                var playerUiRoot = m_PlayerUiRoots[playerIndex];
                if (playerUiRoot != null)
                    ConfigureHudLayout(playerUiRoot, playerCount, playerIndex + 1);
            }
        }

        private void ConfigureHudLayout(RectTransform playerUiRoot, int playerCount, int playerId)
        {
            ConfigureElementScale(playerUiRoot.GetComponent<CanvasScaler>(), playerCount);
            ConfigureHudPadding(playerUiRoot, playerCount, playerId);
        }

        private void ConfigureElementScale(CanvasScaler canvasScaler, int playerCount)
        {
            if (canvasScaler == null)
                return;

            // A screen-space camera Canvas already renders inside camera.rect. Scaling it by the
            // same viewport a second time made HUDs progressively smaller for each split column.
            // Keep the authored Canvas at a stable reference resolution so every child uses the
            // same responsive anchors, no matter how many player viewports are active.
            canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            // The reference height is adjusted instead of scaling the Canvas transform, which
            // preserves every child RectTransform's anchors and avoids reintroducing offsets.
            canvasScaler.referenceResolution = new Vector2(
                UiReferenceResolution.x,
                UiReferenceResolution.y / GetHudScaleForPlayerCount(playerCount));
            canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            // Splits beyond two players are always two rows high. Match the viewport height so
            // narrow columns do not reduce the HUD a second time; the authored HUD still fits in
            // the smallest supported (four-column) viewport.
            canvasScaler.matchWidthOrHeight = 1f;
        }

        private void ConfigureHudPadding(RectTransform playerUiRoot, int playerCount, int playerId)
        {
            var templateSafeArea = playerUiTemplate.Find("SafeArea") as RectTransform;
            var playerSafeArea = playerUiRoot.Find("SafeArea") as RectTransform;

            if (templateSafeArea == null || playerSafeArea == null)
                return;

            var padding = GetHudPaddingForPlayer(playerCount, playerId);
            playerSafeArea.offsetMin = templateSafeArea.offsetMin + new Vector2(padding.left, padding.down);
            playerSafeArea.offsetMax = templateSafeArea.offsetMax - new Vector2(padding.right, padding.up);
        }

        protected float GetHudScaleForPlayerCount(int playerCount)
        {
            return hudScaleByPlayerCount.TryGetValue(playerCount, out var scale)
                ? Mathf.Clamp(scale, 0.5f, 2f)
                : 1f;
        }

        private HudPadding GetHudPaddingForPlayerCount(int playerCount)
        {
            foreach (var overrideEntry in hudPaddingByPlayerCount)
            {
                if (overrideEntry != null && overrideEntry.playerCount == playerCount)
                    return SanitizePadding(overrideEntry.padding);
            }

            return default;
        }

        protected HudPadding GetHudPaddingForPlayer(int playerCount, int playerId)
        {
            foreach (var overrideEntry in hudPaddingByPlayerId)
            {
                if (overrideEntry != null &&
                    overrideEntry.playerCount == playerCount &&
                    overrideEntry.playerId == playerId)
                    return SanitizePadding(overrideEntry.padding);
            }

            return GetHudPaddingForPlayerCount(playerCount);
        }

        private static HudPadding SanitizePadding(HudPadding padding)
        {
            return new HudPadding(
                Mathf.Max(0f, padding.left),
                Mathf.Max(0f, padding.right),
                Mathf.Max(0f, padding.up),
                Mathf.Max(0f, padding.down));
        }

        private static Dictionary<int, float> CreateDefaultHudScaleDictionary()
        {
            return new Dictionary<int, float>
            {
                { 1, 1f },
                { 2, 1f },
                { 3, 1f },
                { 4, 1.3333333f },
                { 5, 1.3333333f },
                { 6, 1.3333333f },
                { 7, 1.3333333f },
                { 8, 1.3333333f }
            };
        }

    }
}
