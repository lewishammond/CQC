using CQC.Game.DebugMenu;
using Eflatun.SceneReference;
using CQC.Game.ShipDefinition;
using Game.Player;
using UnityEngine;
using UnityEngine.ResourceManagement.ResourceProviders;
#if CQC_DEBUG_LOADING && EXT_DEBUG_ENABLE
using extDebug.Notifications;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
#endif

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        partial void DebugAssignMissingShips(IPlayerDatabase playerDatabase);
        partial void DebugLoadingStarted();
        partial void DebugLoadingScene(string sceneName);
        partial void DebugLoadingSceneLoaded(string sceneName);
        partial void DebugLoadingSceneActivated(string sceneName);
        partial void DebugLoadingRequirementsCollected(int loaderCount);
        partial void DebugLoadingLoaderDiscovered(IMustLoadBeforePlay loader);
        partial void DebugLoadingLoaderStarted(IMustLoadBeforePlay loader);
        partial void DebugLoadingLoaderFinished(IMustLoadBeforePlay loader);
        partial void DebugPlayerShipSpawnStarted(int playerIndex, IPlayer player, IShipDefinition shipDefinition);
        partial void DebugPlayerShipSpawned(int playerIndex, IPlayer player, GameObject ship);
        partial void DebugPlayerCameraLookup(IPlayer player, CQC.Game.Splitscreen.SplitscreenCamera camera, bool foundCamera);
        partial void DebugPlayerCameraSetupStarted(int playerCount);
        partial void DebugPlayerCameraSetupCompleted(int cameraCount);
        partial void DebugLoadingComplete();
        partial void DebugLoadingFailed(string error);
#if CQC_DEBUG_LOADING_ADDRESSABLES
        partial void DebugAddressablesLoadStarted(SceneReference sceneReference);
        partial void DebugAddressablesOperationCreated(
            SceneReference sceneReference,
            UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<SceneInstance> operation);
        partial void DebugAddressablesOperationCompleted(
            SceneReference sceneReference,
            UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationHandle<SceneInstance> operation);
#endif
    }
}

#if CQC_DEBUG_LOADING && EXT_DEBUG_ENABLE && CQC_DEBUG_ALLOW_LVL_MENU
namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private readonly object m_LoadingNotificationContext = new();

        [SerializeField, Tooltip("Debug level menu only: ships handed to players that start without one, in player order.")]
        private ShipRoster debugShips;

        partial void DebugAssignMissingShips(IPlayerDatabase playerDatabase)
        {
            if (!GameStartupInfo.HasPendingGame || debugShips == null || debugShips.Count == 0)
                return;

            foreach (var player in playerDatabase.Players)
            {
                player.SelectedShip ??= debugShips[(player.PlayerID - 1) % debugShips.Count];
            }
        }

        partial void DebugLoadingStarted()
        {
            NotifyLoading("Preparing game");
        }

        partial void DebugLoadingScene(string sceneName)
        {
            NotifyLoading($"Loading scene: {sceneName}");
        }

        partial void DebugLoadingRequirementsCollected(int loaderCount)
        {
            NotifyLoading($"Preparing {loaderCount} load requirement(s)");
        }

        partial void DebugLoadingLoaderStarted(IMustLoadBeforePlay loader)
        {
            NotifyLoading($"Loading {GetLoaderName(loader)}");
        }

        partial void DebugPlayerShipSpawnStarted(int playerIndex, IPlayer player, IShipDefinition shipDefinition)
        {
            NotifyLoading($"Spawning player {playerIndex}'s ship");
        }

        partial void DebugPlayerShipSpawned(int playerIndex, IPlayer player, GameObject ship)
        {
            NotifyLoading($"Player {playerIndex}'s ship ready: {ship.name}");
        }

        partial void DebugPlayerCameraLookup(IPlayer player, CQC.Game.Splitscreen.SplitscreenCamera camera, bool foundCamera)
        {
            DN.Notify(foundCamera
                ? $"{DebugNotify.Loading}found camera '{camera.name}' for player {player.PlayerID}."
                : $"{DebugNotify.Loading}no camera found for player {player?.PlayerID}.", DebugNotify.Detail);
        }

        partial void DebugPlayerCameraSetupStarted(int playerCount)
        {
            DN.Notify($"{DebugNotify.Loading}setting up split-screen cameras for {playerCount} player(s).", DebugNotify.Detail);
        }

        partial void DebugPlayerCameraSetupCompleted(int cameraCount)
        {
            DN.Notify($"{DebugNotify.Loading}registered {cameraCount} player-to-camera association(s).", DebugNotify.Detail);
        }

        partial void DebugLoadingComplete()
        {
            DN.Kill(m_LoadingNotificationContext);
            DN.Notify("Game loading complete", DebugNotify.Detail);
        }

        partial void DebugLoadingFailed(string error)
        {
            DN.Kill(m_LoadingNotificationContext);
            DN.Notify($"Game loading failed: {error}", DebugNotify.Warning);
        }

        private void NotifyLoading(string status)
        {
            DN.Notify(m_LoadingNotificationContext, $"{DebugNotify.Loading}{status}", DebugNotify.Persistent);
        }

        private static string GetLoaderName(IMustLoadBeforePlay loader)
        {
            return loader is Component component
                ? component.name
                : loader.GetType().Name;
        }
    }
}
#endif

#if CQC_DEBUG_LOADING_ADDRESSABLES

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        partial void DebugAddressablesLoadStarted(SceneReference sceneReference)
        {
            Debug.Log($"[Loading/Addressables] Load requested: " +
                      $"name='{sceneReference?.Name}', address='{sceneReference?.Address}', " +
                      $"path='{sceneReference?.Path}', guid='{sceneReference?.Guid}', " +
                      $"isEditor={Application.isEditor}, playMode={Application.isPlaying}", this);
        }

        partial void DebugAddressablesOperationCreated(
            SceneReference sceneReference,
            AsyncOperationHandle<SceneInstance> operation)
        {
            Debug.Log($"[Loading/Addressables] Operation created: " +
                      $"name='{sceneReference?.Name}', valid={operation.IsValid()}, " +
                      $"status={operation.Status}, done={operation.IsDone}, " +
                      $"debugName='{operation.DebugName}'", this);
        }

        partial void DebugAddressablesOperationCompleted(
            SceneReference sceneReference,
            AsyncOperationHandle<SceneInstance> operation)
        {
            var exception = operation.OperationException;
            var result = operation.Result;
            var scene = result.Scene;

            Debug.Log($"[Loading/Addressables] Operation completed: " +
                      $"name='{sceneReference?.Name}', address='{sceneReference?.Address}', " +
                      $"status={operation.Status}, valid={operation.IsValid()}, done={operation.IsDone}, " +
                      $"sceneHandleValid={result.Scene.IsValid()}, sceneName='{scene.name}', " +
                      $"scenePath='{scene.path}', loaded={scene.isLoaded}, " +
                      $"exception='{exception?.GetType().Name}: {exception?.Message}'", this);

            if (operation.Status != AsyncOperationStatus.Succeeded || exception != null)
                Debug.LogError($"[Loading/Addressables] Scene load failed for address '{sceneReference?.Address}'. " +
                               $"Full operation exception: {exception}", this);
        }
    }
}
#endif
