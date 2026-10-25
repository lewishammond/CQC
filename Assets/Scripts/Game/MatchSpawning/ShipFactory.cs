using System;
using CQC.Game.Ship;
using CQC.Game.ShipDefinition;
using CQC.Game.Utils.AssetUtils;
using Game.Player;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;

namespace CQC.Game.MatchSpawning
{
    /// <summary>The steps every spawn behaviour shares: making a ship, giving a player its controls, locking it for the intro.</summary>
    public static class ShipFactory
    {
        /// <summary>Makes an inactive ship in <paramref name="scene"/>. Throws when the ship cannot be created.</summary>
        public static async Awaitable<GameObject> CreateAsync(IShipDefinition definition, Scene scene, string label)
        {
            if (definition?.ShipGameObject == null)
                throw new InvalidOperationException($"No ship prefab was configured for {label}.");

            var handle = definition.ShipGameObject.InstantiateAsync();
            GameObject ship;
            try
            {
                ship = await handle;
            }
            catch (Exception exception)
            {
                if (handle.IsValid())
                    Addressables.Release(handle);

                throw new InvalidOperationException($"Could not spawn {label}'s ship: {exception.Message}", exception);
            }

            if (!handle.IsValid() || handle.Status != AsyncOperationStatus.Succeeded || ship == null)
            {
                if (handle.IsValid())
                    Addressables.Release(handle);

                throw new InvalidOperationException($"Could not spawn {label}'s ship.");
            }

            ReleaseAddressableInstanceOnDestroy.Attach(ship, handle);
            ship.AddComponent<SpawnedShipDefinition>().Definition = definition;
            SceneManager.MoveGameObjectToScene(ship, scene);
            ship.SetActive(false);
            // Every ship can die and respawn, with no per-prefab setup.
            ShipLifecycleRig.Install(ship);
            return ship;
        }

        // The ship is flown through the pilot's own InputUser, paired with their devices when they joined.
        public static void AssignPilot(IPlayer player, GameObject ship)
        {
            if (!player.InputUser.valid)
                return;

            var shipInput = ship.GetComponentInChildren<ShipInput>(true);
            if (shipInput == null)
                throw new InvalidOperationException($"Ship {ship.name} has no ShipInput to assign player {player.PlayerID}'s input to.");

            shipInput.AssignUser(player.InputUser);
        }

        // Bots are flown by their AI pilot only, never by the devices a ShipInput listens to before it has a pilot.
        public static void DisconnectInput(GameObject ship)
        {
            var shipInput = ship.GetComponentInChildren<ShipInput>(true);
            if (shipInput != null)
                shipInput.Disconnect();
        }

        // In the arena and simulated from here on, but inert until the match runner hands over control on GO.
        public static void ActivateLocked(GameObject ship)
        {
            ship.SetActive(true);
            var activation = ship.GetComponentInChildren<ShipActivation>(true);
            if (activation != null)
                activation.ActivateControls(false);
        }
    }
}
