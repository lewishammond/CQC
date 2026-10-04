using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using CQC.Game.ShipDefinition;
using Game.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Loading
{
    /// <summary>
    /// Match choices made across the menu scenes (mode, map, ships). Lives on a DontDestroyOnLoad object so it
    /// survives scene transitions; <see cref="GameStartupCoordinator"/> turns it into <see cref="GameLoadingParams"/>
    /// and clears it before loading starts.
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class GameStartupInfo : MonoBehaviour
    {
        private static GameStartupInfo s_Instance;

        private IGameModeDescription m_GameMode;
        private IMapVariant m_Map;
        private readonly Dictionary<IPlayer, IShipDefinition> m_ShipsByPlayer = new();

        /// <summary>True once a game mode has been chosen, i.e. there is a match waiting to be loaded.</summary>
        public static bool HasPendingGame => s_Instance != null && s_Instance.m_GameMode != null;

        public static IGameModeDescription GameMode => s_Instance != null ? s_Instance.m_GameMode : null;
        public static IMapVariant Map => s_Instance != null ? s_Instance.m_Map : null;

        public static void SetGameMode(IGameModeDescription gameMode)
        {
            GetOrCreate().m_GameMode = gameMode;
        }

        public static void SetMap(IMapVariant map)
        {
            GetOrCreate().m_Map = map;
        }

        /// <summary>Overrides the ship for <paramref name="player"/>; otherwise the ship they readied up with is used.</summary>
        public static void SetShipForPlayer(IPlayer player, IShipDefinition ship)
        {
            if (player == null)
                throw new System.ArgumentNullException(nameof(player));

            GetOrCreate().m_ShipsByPlayer[player] = ship;
        }

        /// <summary>
        /// Builds loading params for the players in <paramref name="playerDatabase"/>. Returns false when no game
        /// mode has been chosen. Validation of the result is left to <see cref="GameLoadingParams.ThrowIfInvalid"/>.
        /// </summary>
        public static bool TryCreateLoadingParams(IPlayerDatabase playerDatabase, out GameLoadingParams loadingParams)
        {
            if (!HasPendingGame || playerDatabase == null)
            {
                loadingParams = null;
                return false;
            }

            var info = s_Instance;
            loadingParams = new GameLoadingParams(playerDatabase)
            {
                GameModeDescription = info.m_GameMode,
                GameModeImplementationPrefab = info.m_GameMode.Implementation,
                Map = info.m_Map
            };

            foreach (var player in playerDatabase.Players)
            {
                if (!info.m_ShipsByPlayer.TryGetValue(player, out var ship))
                    ship = player.SelectedShip;

                // Players without a ship are left out so ThrowIfInvalid reports it inside the loading flow.
                if (ship != null)
                    loadingParams.SetShipForPlayer(player, ship);
            }

            return true;
        }

        public static void Clear()
        {
            if (s_Instance == null)
                return;

            var info = s_Instance;
            s_Instance = null;
            info.m_GameMode = null;
            info.m_Map = null;
            info.m_ShipsByPlayer.Clear();

            if (Application.isPlaying)
                Destroy(info.gameObject);
            else
                DestroyImmediate(info.gameObject);
        }

        private static GameStartupInfo GetOrCreate()
        {
            if (s_Instance != null)
                return s_Instance;

            // Assigned here rather than in Awake, which does not run outside Play Mode.
            s_Instance = new GameObject(nameof(GameStartupInfo)).AddComponent<GameStartupInfo>();
            return s_Instance;
        }

        private void Awake()
        {
            if (s_Instance != null && s_Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }
    }
}
