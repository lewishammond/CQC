using System;
using System.Collections.Generic;
using CQC.Game.AI.Bots;
using CQC.Game.Ship;
using CQC.Game.ShipDefinition;
using CQC.Game.ShipSpawner;
using CQC.Game.Utils;
using CQC.Game.Utils.AssetUtils;
using Game.Player;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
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

            internal async Awaitable<bool> SpawnPlayerShipsAsync(GameLoadingParams loadingParams, Scene levelScene)
            {
                await Awaitable.MainThreadAsync();
                ClearSpawnedPlayerShips();
                m_Coordinator.SetLoadingState(LoadingState.SpawningPlayerShips);

                try
                {
                    var spawnedShips = await SpawnAsync(loadingParams, levelScene);

                    m_Coordinator.m_PlayerShips.AddRange(spawnedShips.Ships);
                    foreach (var (player, ship) in spawnedShips.ShipsByPlayer)
                        m_Coordinator.m_PlayerShipsByPlayer.Add(player, ship);
                    foreach (var (bot, ship) in spawnedShips.ShipsByBot)
                    {
                        m_Coordinator.m_Bots.Add(bot);
                        m_Coordinator.m_BotShipsByBot.Add(bot, ship);
                    }
                    ApplyMatchSettings(loadingParams.Match, spawnedShips.Ships);
                    ApplyMatchSettings(loadingParams.Match, spawnedShips.ShipsByBot.Values);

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

            // Ships start with the match's flight assist; pilots can still toggle it from there.
            private static void ApplyMatchSettings(MatchSettings match, IEnumerable<GameObject> ships)
            {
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

                foreach (var ship in m_Coordinator.m_BotShipsByBot.Values)
                {
                    if (ship != null)
                        Destroy(ship);
                }

                m_Coordinator.m_PlayerShips.Clear();
                m_Coordinator.m_PlayerShipsByPlayer.Clear();
                m_Coordinator.m_PlayerCamerasByPlayer.Clear();
                m_Coordinator.m_Bots.Clear();
                m_Coordinator.m_BotShipsByBot.Clear();
            }

            private async Awaitable<Result> SpawnAsync(GameLoadingParams loadingParams, Scene levelScene)
            {
                if (!levelScene.IsValid() || !levelScene.isLoaded)
                    throw new InvalidOperationException(
                        "Player ships cannot be spawned before the level scene is loaded.");

                var ships = new List<GameObject>();
                var shipsByPlayer = new Dictionary<IPlayer, GameObject>();
                var shipsByBot = new Dictionary<IParticipant, GameObject>();
                var players = loadingParams.Players;

                var spawners = MonoBehaviourUtils.FindMonoBehavioursInSceneThatImplements<IStartingSpawner>();
                var usedSpawners = new HashSet<IStartingSpawner>();

                try
                {
                    var playerIndex = 0;
                    foreach (var player in players)
                    {
                        if (!loadingParams.GetShipForPlayer(player, out var shipDefinition) ||
                            shipDefinition?.ShipGameObject == null)
                        {
                            throw new InvalidOperationException(
                                $"No ship prefab was configured for player {playerIndex + 1}.");
                        }

#if CQC_DEBUG_LOADING && EXT_DEBUG_ENABLE
                        DN.Notify($"Spawning player {playerIndex + 1}'s ship", 1f);
#endif
                        var ship = await InstantiateShipAsync(shipDefinition, playerIndex + 1);
                        SceneManager.MoveGameObjectToScene(ship, levelScene);
                        ship.SetActive(false);
                        ships.Add(ship);
                        shipsByPlayer.Add(player, ship);
                        player.SpawnedShip = ship;
                        AssignPilot(player, ship);

                        playerIndex++;
                        m_OnProgress?.Invoke(playerIndex / (float)players.Count, ship.name);
#if CQC_DEBUG_LOADING && EXT_DEBUG_ENABLE
                        DN.Notify($"Player {playerIndex}'s ship ready: {ship.name}", 1f);
#endif
                        await Awaitable.NextFrameAsync();

                        usedSpawners.Add(SetShipSpawn(player, spawners));
                        // Every ship is visible to bots, players' included.
                        BotShipInstaller.RegisterShip(ship, player.PilotName, 0);
                        ActivateLocked(ship);

                        await Awaitable.NextFrameAsync();
                    }

                    await SpawnBotsAsync(loadingParams, levelScene, spawners, usedSpawners, shipsByBot);
                    return new Result(ships, shipsByPlayer, shipsByBot);
                }
                catch
                {
                    foreach (var ship in ships)
                    {
                        if (ship != null)
                            Destroy(ship);
                    }
                    foreach (var ship in shipsByBot.Values)
                    {
                        if (ship != null)
                            Destroy(ship);
                    }

                    throw;
                }
            }

            // Bots take the start slots after the players' (2 players + 2 bots = slots 3 and 4) and get no camera.
            private async Awaitable SpawnBotsAsync(GameLoadingParams loadingParams, Scene levelScene,
                IEnumerable<IStartingSpawner> spawners, HashSet<IStartingSpawner> usedSpawners,
                Dictionary<IParticipant, GameObject> shipsByBot)
            {
                var settings = loadingParams.Bots;
                if (settings == null || settings.Count == 0)
                    return;

                var table = m_Coordinator.botDifficulties;
                if (table == null)
                    Debug.LogWarning("GameStartupCoordinator has no Bot Difficulties table; bots will spawn but not think.", m_Coordinator);

                var takenColors = new List<Color>();
                IShipDefinition fallbackShip = null;
                foreach (var player in loadingParams.Players)
                {
                    takenColors.Add(player.PlayerColor);
                    if (fallbackShip == null)
                        loadingParams.GetShipForPlayer(player, out fallbackShip);
                }

                var database = BotDatabase.Instance;
                int humanCount = loadingParams.PlayerCount;
                for (int i = 0; i < settings.Count; i++)
                {
                    var participant = database.GetOrCreate(settings.Bots[i], settings.CountsForLeaderboard, takenColors);
                    takenColors.Add(participant.Color);
                    var profile = table != null ? table.Get(participant.Difficulty) : null;
                    var shipDefinition = profile != null ? profile.PickShip(i, fallbackShip) : fallbackShip;
                    if (shipDefinition?.ShipGameObject == null)
                        throw new InvalidOperationException($"No ship is set up for bot {participant.Name}.");

                    int slot = humanCount + i + 1;
                    var spawner = BotShipInstaller.PickSpawner(slot, spawners, usedSpawners);
                    if (spawner == null)
                    {
                        Debug.LogWarning($"The level has no free start spawner for bot {participant.Name}; leaving it out.", m_Coordinator);
                        continue;
                    }

                    var ship = await InstantiateShipAsync(shipDefinition, slot);
                    SceneManager.MoveGameObjectToScene(ship, levelScene);
                    shipsByBot.Add(participant, ship);
                    BotShipInstaller.InstallBot(ship, participant, profile);

                    usedSpawners.Add(spawner);
                    spawner.SpawnShipStarting(ship);
                    ActivateLocked(ship);
                    await Awaitable.NextFrameAsync();
                }
            }

            // In the arena and simulated from here on, but inert until the match runner hands over control on GO.
            private static void ActivateLocked(GameObject ship)
            {
                ship.SetActive(true);
                var activation = ship.GetComponentInChildren<ShipActivation>(true);
                if (activation != null)
                    activation.ActivateControls(false);
            }

            // The ship is flown through the pilot's own InputUser, paired with their devices when they joined.
            private static void AssignPilot(IPlayer player, GameObject ship)
            {
                if (!player.InputUser.valid)
                    return;

                var shipInput = ship.GetComponentInChildren<ShipInput>(true);
                if (shipInput == null)
                    throw new InvalidOperationException($"Ship {ship.name} has no ShipInput to assign player {player.PlayerID}'s input to.");

                shipInput.AssignUser(player.InputUser);
            }

            private IStartingSpawner SetShipSpawn(IPlayer player, IEnumerable<IStartingSpawner> spawners)
            {
                Debug.Assert(player.SpawnedShip != null, "Spawned Ship is NULL");

                foreach (var startingSpawner in spawners)
                {
                    if (startingSpawner.IsStartingSpawnerForPlayer(player) && startingSpawner.CanSpawnNow())
                    {
                        startingSpawner.SpawnShipStarting(player.SpawnedShip);
                        return startingSpawner;
                    }
                }

                throw new InvalidOperationException($"Did not find Spawner for {player.PlayerID}");
            }

            private static async Awaitable<GameObject> InstantiateShipAsync(
                IShipDefinition shipDefinition,
                int playerIndex)
            {
                var handle = shipDefinition.ShipGameObject.InstantiateAsync();
                GameObject ship;
                try
                {
                    ship = await handle;
                }
                catch (Exception exception)
                {
                    if (handle.IsValid())
                        Addressables.Release(handle);

                    throw new InvalidOperationException(
                        $"Could not spawn player {playerIndex}'s ship: {exception.Message}", exception);
                }

                if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded || ship == null)
                {
                    if (handle.IsValid())
                        Addressables.Release(handle);

                    throw new InvalidOperationException($"Could not spawn player {playerIndex}'s ship.");
                }

                ReleaseAddressableInstanceOnDestroy.Attach(ship, handle);
                ship.SetActive(false);
                return ship;
            }

            private sealed class Result
            {
                public Result(List<GameObject> ships, Dictionary<IPlayer, GameObject> shipsByPlayer,
                    Dictionary<IParticipant, GameObject> shipsByBot)
                {
                    Ships = ships;
                    ShipsByPlayer = shipsByPlayer;
                    ShipsByBot = shipsByBot;
                }

                public IReadOnlyList<GameObject> Ships { get; }
                public IReadOnlyDictionary<IPlayer, GameObject> ShipsByPlayer { get; }
                public IReadOnlyDictionary<IParticipant, GameObject> ShipsByBot { get; }
            }
        }

        [SerializeField, Tooltip("Which bot difficulty profile (ship, brain, skill) each Bot Setup difficulty uses.")]
        private BotDifficultyTable botDifficulties;

        private readonly List<GameObject> m_PlayerShips = new();
        private readonly List<IParticipant> m_Bots = new();
        private readonly Dictionary<IParticipant, GameObject> m_BotShipsByBot = new();
        private readonly Dictionary<IPlayer, GameObject> m_PlayerShipsByPlayer = new();
        private readonly Dictionary<IPlayer, CQC.Game.Splitscreen.SplitscreenCamera> m_PlayerCamerasByPlayer = new();

        public IReadOnlyList<GameObject> PlayerShips => m_PlayerShips;
        public IReadOnlyDictionary<IPlayer, GameObject> PlayerShipsByPlayer => m_PlayerShipsByPlayer;
        public IReadOnlyDictionary<IPlayer, CQC.Game.Splitscreen.SplitscreenCamera> PlayerCamerasByPlayer => m_PlayerCamerasByPlayer;
        /// <summary>Bots in this match, in Bot Setup order.</summary>
        public IReadOnlyList<IParticipant> Bots => m_Bots;
        public IReadOnlyDictionary<IParticipant, GameObject> BotShipsByBot => m_BotShipsByBot;

        public bool GetCameraForPlayer(IPlayer player, out CQC.Game.Splitscreen.SplitscreenCamera camera)
        {
            var foundCamera = m_PlayerCamerasByPlayer.TryGetValue(player, out camera);
            DebugPlayerCameraLookup(player, camera, foundCamera);
            return foundCamera;
        }

        private async Awaitable<bool> SpawnPlayerShipsAsync(GameLoadingParams loadingParams, Scene levelScene)
        {
            var spawner = new ShipSpawnerService(this);
            return await spawner.SpawnPlayerShipsAsync(loadingParams, levelScene);
        }

    }
}
