using System;
using System.Collections.Generic;
using CQC.Game.ShipDefinition;
using Game.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private readonly List<GameObject> m_PlayerShips = new();
        private readonly Dictionary<IPlayer, GameObject> m_PlayerShipsByPlayer = new();
        private readonly Dictionary<IPlayer, CQC.Game.Splitscreen.SplitscreenCamera> m_PlayerCamerasByPlayer = new();

        public IReadOnlyList<GameObject> PlayerShips => m_PlayerShips;
        public IReadOnlyDictionary<IPlayer, GameObject> PlayerShipsByPlayer => m_PlayerShipsByPlayer;
        public IReadOnlyDictionary<IPlayer, CQC.Game.Splitscreen.SplitscreenCamera> PlayerCamerasByPlayer => m_PlayerCamerasByPlayer;

        public bool GetCameraForPlayer(IPlayer player, out CQC.Game.Splitscreen.SplitscreenCamera camera)
        {
            var foundCamera = m_PlayerCamerasByPlayer.TryGetValue(player, out camera);
            DebugPlayerCameraLookup(player, camera, foundCamera);
            return foundCamera;
        }

        private void SetupPlayerCameras(IReadOnlyCollection<IPlayer> players)
        {
            m_PlayerCamerasByPlayer.Clear();
            DebugPlayerCameraSetupStarted(players.Count);

            var controllers = FindObjectsByType<CQC.Game.Splitscreen.SplitscreenController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            foreach (var controller in controllers)
                controller.SetupForPlayers(players);

            foreach (var player in players)
            {
                foreach (var controller in controllers)
                {
                    if (!controller.GetCameraForPlayer(player, out var camera))
                        continue;

                    if (!m_PlayerCamerasByPlayer.TryAdd(player, camera))
                    {
                        throw new InvalidOperationException(
                            $"More than one split-screen camera was configured for player {player.PlayerID}.");
                    }
                }

                if (!m_PlayerCamerasByPlayer.ContainsKey(player))
                    throw new InvalidOperationException($"No split-screen camera was configured for player {player.PlayerID}.");
            }

            DebugPlayerCameraSetupCompleted(m_PlayerCamerasByPlayer.Count);
        }

        private async Awaitable<bool> SpawnPlayerShipsAsync(GameLoadingParams loadingParams, Scene levelScene)
        {
            await Awaitable.MainThreadAsync();
            ClearSpawnedPlayerShips();
            SetLoadingState(LoadingState.SpawningPlayerShips);

            try
            {
                var spawner = new PlayerShipSpawner(
                    OnPlayerShipSpawnProgress,
                    DebugPlayerShipSpawnStarted,
                    DebugPlayerShipSpawned);
                var spawnedShips = await spawner.SpawnAsync(loadingParams, levelScene);

                m_PlayerShips.AddRange(spawnedShips.Ships);
                foreach (var (player, ship) in spawnedShips.ShipsByPlayer)
                    m_PlayerShipsByPlayer.Add(player, ship);

                SetupPlayerCameras(loadingParams.Players);

                foreach (var (player, ship) in m_PlayerShipsByPlayer)
                    m_PlayerCamerasByPlayer[player].SetShipTarget(ship.transform);

                return true;
            }
            catch (Exception exception)
            {
                Fail(exception.Message);
                return false;
            }
        }

        private void OnPlayerShipSpawnProgress(float progress, string shipName)
        {
            SetLoadingState(LoadingState.SpawningPlayerShips, progress, shipName);
        }

        private void ClearSpawnedPlayerShips()
        {
            foreach (var ship in m_PlayerShips)
            {
                if (ship != null)
                    Destroy(ship);
            }

            m_PlayerShips.Clear();
            m_PlayerShipsByPlayer.Clear();
            m_PlayerCamerasByPlayer.Clear();
        }
    }
}
