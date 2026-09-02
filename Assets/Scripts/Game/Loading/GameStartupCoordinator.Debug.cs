using Eflatun.SceneReference;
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
        partial void DebugLoadingStarted();
        partial void DebugLoadingScene(string sceneName);
        partial void DebugLoadingSceneLoaded(string sceneName);
        partial void DebugLoadingSceneActivated(string sceneName);
        partial void DebugLoadingRequirementsCollected(int loaderCount);
        partial void DebugLoadingLoaderDiscovered(IMustLoadBeforePlay loader);
        partial void DebugLoadingLoaderStarted(IMustLoadBeforePlay loader);
        partial void DebugLoadingLoaderFinished(IMustLoadBeforePlay loader);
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
        private static GameLoadingParams s_PendingLoadingParams;

        internal static void SetPendingLoadingParams(GameLoadingParams loadingParams)
        {
            s_PendingLoadingParams = loadingParams;
        }

        private void Start()
        {
            if (s_PendingLoadingParams == null)
                return;

            var loadingParams = s_PendingLoadingParams;
            s_PendingLoadingParams = null;
            LoadLevel(loadingParams);
        }

        private readonly object m_LoadingNotificationContext = new();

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

        partial void DebugLoadingComplete()
        {
            DN.Kill(m_LoadingNotificationContext);
            DN.Notify("Game loading complete", 3f);
        }

        partial void DebugLoadingFailed(string error)
        {
            DN.Kill(m_LoadingNotificationContext);
            DN.Notify($"Game loading failed: {error}", 10f);
        }

        private void NotifyLoading(string status)
        {
            DN.Notify(m_LoadingNotificationContext, $"Loading: {status}", -1f);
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
