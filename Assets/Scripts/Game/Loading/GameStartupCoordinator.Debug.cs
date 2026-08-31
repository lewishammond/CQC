#if CQC_DEBUG_LOADING && EXT_DEBUG_ENABLE
using System.Collections.Generic;
using extDebug.Notifications;
using UnityEngine;
using Eflatun.SceneReference;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;


namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private readonly object m_OverallNotificationContext = new();
        private readonly object m_SceneNotificationContext = new();
        private readonly Dictionary<IMustLoadBeforePlay, object> m_LoaderNotificationContexts = new();

        partial void DebugLoadingStarted()
        {
            NotifyOverall("Preparing game");
        }

        partial void DebugLoadingScene(string sceneName)
        {
            NotifyScene($"Loading scene: {sceneName}");
        }

        partial void DebugLoadingSceneLoaded(string sceneName)
        {
            DN.Notify($"Scene loaded: {sceneName}", 3f);
        }

        partial void DebugLoadingSceneActivated(string sceneName)
        {
            DN.Notify($"Scene activated: {sceneName}", 3f);
        }

        partial void DebugLoadingRequirementsCollected(int loaderCount)
        {
            NotifyOverall($"Found {loaderCount} load requirement(s)");
        }

        partial void DebugLoadingLoaderDiscovered(IMustLoadBeforePlay loader)
        {
            NotifyLoader(loader, $"Queued: {loader.LoadingStatus}");
        }

        partial void DebugLoadingLoaderStarted(IMustLoadBeforePlay loader)
        {
            NotifyLoader(loader, $"Loading: {loader.LoadingStatus}");
        }

        partial void DebugLoadingLoaderFinished(IMustLoadBeforePlay loader)
        {
            var status = loader.HasLoadFailed
                ? $"Failed: {loader.LoadingStatus}"
                : $"Ready: {loader.LoadingStatus} ({loader.LoadProgress:P0})";
            DN.Notify(GetLoaderNotificationContext(loader), status, 4f);
        }

        partial void DebugLoadingComplete()
        {
            DN.Kill(m_OverallNotificationContext);
            DN.Kill(m_SceneNotificationContext);
            ClearLoaderNotifications();
            DN.Notify("Game loading complete");
        }

        partial void DebugLoadingFailed(string error)
        {
            DN.Kill(m_OverallNotificationContext);
            DN.Kill(m_SceneNotificationContext);
            DN.Notify($"Game loading failed: {error}", 10f);
        }

        private void NotifyOverall(string status)
        {
            DN.Notify(m_OverallNotificationContext, $"Loading: {status}", -1f);
        }

        private void NotifyScene(string status)
        {
            DN.Notify(m_SceneNotificationContext, status, -1f);
        }

        private void NotifyLoader(IMustLoadBeforePlay loader, string status)
        {
            DN.Notify(GetLoaderNotificationContext(loader), $"{GetLoaderName(loader)} — {status}", -1f);
        }

        private object GetLoaderNotificationContext(IMustLoadBeforePlay loader)
        {
            if (!m_LoaderNotificationContexts.TryGetValue(loader, out var context))
            {
                context = new object();
                m_LoaderNotificationContexts.Add(loader, context);
            }

            return context;
        }

        private void ClearLoaderNotifications()
        {
            foreach (var context in m_LoaderNotificationContexts.Values)
                DN.Kill(context);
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
