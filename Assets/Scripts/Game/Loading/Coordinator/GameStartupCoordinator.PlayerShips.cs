using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.MatchSpawning;
using CQC.Game.Localization;
using CQC.Game.Ship;
using CQC.Game.Teams;
using Game.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
#if CQC_DEBUG_LOADING && EXT_DEBUG_ENABLE
using extDebug.Notifications;
#endif

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private sealed class ShipSpawnerService
        {
            private readonly GameStartupCoordinator m_Coordinator;
            private readonly Action<float, string> m_OnProgress;

            public ShipSpawnerService(GameStartupCoordinator coordinator)
            {
                m_Coordinator = coordinator;
                m_OnProgress = OnPlayerShipSpawnProgress;
            }

            private void OnPlayerShipSpawnProgress(float progress, string shipName) =>
                m_Coordinator.SetLoadingState(LoadingState.SpawningPlayerShips, progress, shipName);

            internal async Awaitable<bool> SpawnPlayerShipsAsync(
                GameLoadingParams loadingParams, Scene levelScene, IMatchSpawnBehaviour spawnBehaviour)
            {
                await Awaitable.MainThreadAsync();
                ClearSpawnedPlayerShips();
                m_Coordinator.SetLoadingState(LoadingState.SpawningPlayerShips);

                try
                {
                    var spawned = await spawnBehaviour.SpawnAsync(BuildRequest(loadingParams, levelScene));

                    m_Coordinator.m_PlayerShips.AddRange(spawned.Ships);
                    m_Coordinator.m_BotShips.AddRange(spawned.BotShips);
                    foreach (var (player, ship) in spawned.ShipsByPlayer)
                        m_Coordinator.m_PlayerShipsByPlayer.Add(player, ship);
                    ApplyMatchSettings(loadingParams.Match, spawned.Ships);

                    SetupPlayerCameras(loadingParams.Players);

                    foreach (var (player, ship) in m_Coordinator.m_PlayerShipsByPlayer)
                    {
                        var camera = m_Coordinator.m_PlayerCamerasByPlayer[player];
                        camera.SetShipTarget(ship.transform);

                        // Speed lines belong to the pilot's own view; other players' cameras skip them.
                        var speedLines = ship.GetComponentInChildren<ShipSpeedLines>(true);
                        if (speedLines != null)
                            speedLines.SetOwnerCamera(camera.WorldCamera);
                    }

                    return true;
                }
                catch (Exception exception)
                {
                    m_Coordinator.Fail(exception.Message);
                    return false;
                }
            }

            private MatchSpawnRequest BuildRequest(GameLoadingParams loadingParams, Scene levelScene)
            {
                bool teamBased = loadingParams.TeamBased;
                var players = new List<PlayerShipChoice>();
                foreach (var player in loadingParams.Players)
                {
                    if (!loadingParams.GetShipForPlayer(player, out var shipDefinition) ||
                        shipDefinition?.ShipGameObject == null)
                    {
                        throw new InvalidOperationException(
                            $"No ship prefab was configured for player {player.PlayerID}.");
                    }

                    players.Add(new PlayerShipChoice(player, shipDefinition,
                        teamBased ? player.TeamOrDefault : TeamId.None));
                }

                var bots = new List<BotRequest>();
                var botList = loadingParams.Bots.Bots;
                var brainLayer = (loadingParams.GameModeDescription as GameModeDescription)?.BotBrainLayerAsset;
                for (int i = 0; i < botList.Count; i++)
                {
                    var bot = botList[i];
                    var team = teamBased ? loadingParams.Bots.BotTeamOf(i, players.Count) : TeamId.None;
                    bots.Add(new BotRequest(bot.Name, (int)bot.Difficulty, team, brainLayer, bot.Ship));
                }

                return new MatchSpawnRequest
                {
                    LevelScene = levelScene,
                    Players = players,
                    Bots = bots,
                    TeamBased = teamBased,
                    TeamNames = !teamBased ? null
                        : loadingParams.TeamNames is { Length: TeamIds.Count } names ? names
                        : new[] { TextTables.Ui(global::Game.Player.Team.NameKey(TeamId.A)), TextTables.Ui(global::Game.Player.Team.NameKey(TeamId.B)) },
                    OnProgress = m_OnProgress,
                };
            }

            // Ships start with the match's flight assist; pilots can still toggle it from there.
            private static void ApplyMatchSettings(MatchSettings match, IEnumerable<GameObject> ships)
            {
                FriendlyFire.Enabled = match != null && match.FriendlyFire;
                if (match == null)
                    return;
                foreach (var ship in ships) {
                    var movement = ship != null ? ship.GetComponentInChildren<ShipMovement>(true) : null;
                    if (movement != null)
                        movement.SetFlightAssist(match.FlightAssist);
                }
            }

            private void SetupPlayerCameras(IReadOnlyCollection<IPlayer> players)
            {
                m_Coordinator.m_PlayerCamerasByPlayer.Clear();
                m_Coordinator.DebugPlayerCameraSetupStarted(players.Count);

                var controllers = FindObjectsByType<CQC.Game.Splitscreen.SplitscreenController>(
                    FindObjectsInactive.Include);
                foreach (var controller in controllers)
                {
                    if (controller.gameObject.scene.IsValid() && controller.gameObject.scene.isLoaded)
                        controller.SetupForPlayers(players);
                }

                foreach (var player in players)
                {
                    foreach (var controller in controllers)
                    {
                        if (!controller.GetCameraForPlayer<CQC.Game.Splitscreen.SplitscreenCamera>(player, out var camera))
                            continue;

                        if (!m_Coordinator.m_PlayerCamerasByPlayer.TryAdd(player, camera))
                            throw new InvalidOperationException(
                                $"More than one split-screen camera was configured for player {player.PlayerID}.");
                    }

                    if (!m_Coordinator.m_PlayerCamerasByPlayer.ContainsKey(player))
                        throw new InvalidOperationException(
                            $"No split-screen camera was configured for player {player.PlayerID}.");
                }

                m_Coordinator.DebugPlayerCameraSetupCompleted(
                    m_Coordinator.m_PlayerCamerasByPlayer.Count);
            }

            private void ClearSpawnedPlayerShips()
            {
                foreach (var ship in m_Coordinator.m_PlayerShips)
                {
                    if (ship != null)
                        Destroy(ship);
                }

                m_Coordinator.m_PlayerShips.Clear();
                m_Coordinator.m_BotShips.Clear();
                m_Coordinator.m_PlayerShipsByPlayer.Clear();
                m_Coordinator.m_PlayerCamerasByPlayer.Clear();
            }
        }

        // Every ship in the match, bots included.
        private readonly List<GameObject> m_PlayerShips = new();
        private readonly List<GameObject> m_BotShips = new();
        private readonly Dictionary<IPlayer, GameObject> m_PlayerShipsByPlayer = new();
        private readonly Dictionary<IPlayer, CQC.Game.Splitscreen.SplitscreenCamera> m_PlayerCamerasByPlayer = new();

        public IReadOnlyList<GameObject> PlayerShips => m_PlayerShips;
        public IReadOnlyList<GameObject> BotShips => m_BotShips;
        public IReadOnlyDictionary<IPlayer, GameObject> PlayerShipsByPlayer => m_PlayerShipsByPlayer;
        public IReadOnlyDictionary<IPlayer, CQC.Game.Splitscreen.SplitscreenCamera> PlayerCamerasByPlayer => m_PlayerCamerasByPlayer;

        public bool GetCameraForPlayer(IPlayer player, out CQC.Game.Splitscreen.SplitscreenCamera camera)
        {
            var foundCamera = m_PlayerCamerasByPlayer.TryGetValue(player, out camera);
            DebugPlayerCameraLookup(player, camera, foundCamera);
            return foundCamera;
        }

        private async Awaitable<bool> SpawnPlayerShipsAsync(
            GameLoadingParams loadingParams, Scene levelScene, IMatchSpawnBehaviour spawnBehaviour)
        {
            var spawner = new ShipSpawnerService(this);
            return await spawner.SpawnPlayerShipsAsync(loadingParams, levelScene, spawnBehaviour);
        }

    }
}
