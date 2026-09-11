using System;
using System.Collections.Generic;
using CQC.Game.ShipDefinition;
using CQC.Game.Utils.AssetUtils;
using Game.Player;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    internal sealed class PlayerShipSpawner
    {
        internal sealed class Result
        {
            public Result(List<GameObject> ships, Dictionary<IPlayer, GameObject> shipsByPlayer)
            {
                Ships = ships;
                ShipsByPlayer = shipsByPlayer;
            }

            public IReadOnlyList<GameObject> Ships { get; }
            public IReadOnlyDictionary<IPlayer, GameObject> ShipsByPlayer { get; }
        }

        private readonly Action<float, string> m_OnProgress;
        private readonly Action<int, IPlayer, IShipDefinition> m_OnSpawnStarted;
        private readonly Action<int, IPlayer, GameObject> m_OnSpawned;

        public PlayerShipSpawner(
            Action<float, string> onProgress,
            Action<int, IPlayer, IShipDefinition> onSpawnStarted,
            Action<int, IPlayer, GameObject> onSpawned)
        {
            m_OnProgress = onProgress;
            m_OnSpawnStarted = onSpawnStarted;
            m_OnSpawned = onSpawned;
        }

        public async Awaitable<Result> SpawnAsync(GameLoadingParams loadingParams, Scene levelScene)
        {
            if (!levelScene.IsValid() || !levelScene.isLoaded)
                throw new InvalidOperationException("Player ships cannot be spawned before the level scene is loaded.");

            var ships = new List<GameObject>();
            var shipsByPlayer = new Dictionary<IPlayer, GameObject>();
            var players = loadingParams.Players;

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

                    m_OnSpawnStarted?.Invoke(playerIndex + 1, player, shipDefinition);
                    var ship = await InstantiateShipAsync(shipDefinition, playerIndex + 1);
                    SceneManager.MoveGameObjectToScene(ship, levelScene);
                    ship.SetActive(false);
                    ships.Add(ship);
                    shipsByPlayer.Add(player, ship);
                    player.SpawnedShip = ship;

                    playerIndex++;
                    m_OnProgress?.Invoke(playerIndex / (float)players.Count, ship.name);
                    m_OnSpawned?.Invoke(playerIndex, player, ship);
                    await Awaitable.NextFrameAsync();
                }

                return new Result(ships, shipsByPlayer);
            }
            catch
            {
                foreach (var ship in ships)
                {
                    if (ship != null)
                        UnityEngine.Object.Destroy(ship);
                }

                throw;
            }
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
    }
}
