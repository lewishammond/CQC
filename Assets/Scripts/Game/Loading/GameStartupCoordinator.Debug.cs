#if CQC_DEBUG_LOADING
using System.Collections.Generic;
using extDebug.Notifications;
using UnityEngine;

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
