using Eflatun.SceneReference;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private async Awaitable<(bool loaded, SceneInstance scene)> LoadSceneAsync(
            SceneReference sceneReference,
            bool activateOnLoad,
            LoadingState loadingState,
            string loadingDetail)
        {
            if (sceneReference.TryGetAddress(out _) || Application.isEditor)
                return await LoadAddressablesSceneAsync(sceneReference, activateOnLoad, loadingState, loadingDetail);

            return await LoadBuiltInSceneAsync(sceneReference, loadingState, loadingDetail);
        }

        private async Awaitable<(bool loaded, SceneInstance scene)> LoadBuiltInSceneAsync(
            SceneReference sceneReference,
            LoadingState loadingState,
            string loadingDetail)
        {
            var operation = SceneManager.LoadSceneAsync(sceneReference.Path, LoadSceneMode.Additive);
            if (operation == null)
            {
                Fail($"Could not begin loading scene '{sceneReference.Name}'.");
                return (false, default);
            }

            operation.allowSceneActivation = false;

            while (!operation.isDone && operation.progress < 0.9f)
            {
                SetLoadingState(loadingState, operation.progress / 0.9f, loadingDetail);
                await Awaitable.NextFrameAsync();
            }

            // Built-in scene loading stalls at 90% while activation is disabled. The
            // addressables path returns a SceneInstance that can be activated by its caller;
            // built-in scenes must be activated here before returning.
            operation.allowSceneActivation = true;
            while (!operation.isDone)
            {
                SetLoadingState(loadingState, 1f, loadingDetail);
                await Awaitable.NextFrameAsync();
            }

            return (true, default);
        }

        private async Awaitable<(bool loaded, SceneInstance Scene)> LoadAddressablesSceneAsync(
            SceneReference sceneReference,
            bool activateOnLoad,
            LoadingState loadingState,
            string loadingDetail)
        {
#if CQC_DEBUG_LOADING_ADDRESSABLES
            DebugAddressablesLoadStarted(sceneReference);
#endif
            var operation = Addressables.LoadSceneAsync(
                sceneReference.Address,
                LoadSceneMode.Additive,
                activateOnLoad);
#if CQC_DEBUG_LOADING_ADDRESSABLES
            DebugAddressablesOperationCreated(sceneReference, operation);
#endif
            if (!operation.IsValid())
            {
                Fail($"Could not begin loading scene '{sceneReference.Name}'.");
                return (false, default);
            }

            var timeoutAt = Time.realtimeSinceStartup + k_SceneLoadTimeoutSeconds;
            while (!operation.IsDone && Time.realtimeSinceStartup < timeoutAt)
            {
                SetLoadingState(loadingState, operation.PercentComplete, loadingDetail);
                await Awaitable.NextFrameAsync();
            }

            if (!operation.IsDone)
            {
                Fail($"Timed out loading scene '{sceneReference.Name}'.");
                return (false, default);
            }

#if CQC_DEBUG_LOADING_ADDRESSABLES
            DebugAddressablesOperationCompleted(sceneReference, operation);
#endif

            if (operation.Status != UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded)
            {
                Fail($"Failed to load scene '{sceneReference.Name}': {operation.OperationException}");
                return (false, default);
            }

            return (true, operation.Result);
        }
    }
}
