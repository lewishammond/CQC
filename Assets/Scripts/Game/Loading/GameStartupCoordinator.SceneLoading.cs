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
            float progressStart,
            float progressEnd)
        {
            if (sceneReference.TryGetAddress(out _) || Application.isEditor)
                return await LoadAddressablesSceneAsync(sceneReference, activateOnLoad, progressStart, progressEnd);

            return await LoadBuiltInSceneAsync(sceneReference, progressStart, progressEnd);
        }

        private async Awaitable<(bool loaded, SceneInstance scene)> LoadBuiltInSceneAsync(
            SceneReference sceneReference,
            float progressStart,
            float progressEnd)
        {
            var operation = SceneManager.LoadSceneAsync(sceneReference.Path, LoadSceneMode.Additive);
            if (operation == null)
            {
                Fail($"Could not begin loading scene '{sceneReference.Name}'.");
                return (false, default);
            }

            operation.allowSceneActivation = false;

            while (!operation.isDone)
            {
                SetLoadingState(Mathf.Lerp(progressStart, progressEnd, operation.progress / 0.9f),
                    $"Loading scene: {sceneReference.Name}");
                await Awaitable.NextFrameAsync();
            }

            return (true, default);
        }

        private async Awaitable<(bool loaded, SceneInstance Scene)> LoadAddressablesSceneAsync(
            SceneReference sceneReference,
            bool activateOnLoad,
            float progressStart,
            float progressEnd)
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
                SetLoadingState(Mathf.Lerp(progressStart, progressEnd, operation.PercentComplete),
                    $"Loading scene: {sceneReference.Name}");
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
