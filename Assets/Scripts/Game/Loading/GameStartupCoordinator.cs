using System;
using System.Collections.Generic;
using Eflatun.SceneReference;
using CQC.Game.Loading;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    [DefaultExecutionOrder(-10000)]
    public sealed partial class GameStartupCoordinator : MonoBehaviour
    {
        private const float k_SceneLoadTimeoutSeconds = 30f;

        [SerializeField] private SceneReference GameScene;

        private readonly List<IMustLoadBeforePlay> m_Loaders = new();

        public async void LoadLevel(SceneReference levelScene)
        {
            try
            {
                if (levelScene == null)
                    throw new ArgumentNullException(nameof(levelScene));

                await LoadGameAsync(levelScene);
            }
            catch (Exception e)
            {
                Fail(e.Message);
                Debug.LogException(e);
            }
        }

        private async Awaitable LoadGameAsync(SceneReference levelScene)
        {
            await Awaitable.MainThreadAsync();

            DebugLoadingStarted();

            // Unity blocks subsequent async scene loads while a previous scene is waiting for
            // activation. Activate the support scene before beginning the deferred level load.
            DebugLoadingScene(GameScene.Name);
            var gameLoadAttempt = await LoadSceneAsync(GameScene, activateOnLoad: true);
            if (!gameLoadAttempt.loaded)
                return;

            DebugLoadingSceneLoaded(GameScene.Name);
            DebugLoadingSceneActivated(GameScene.Name);

            // Give newly loaded scene objects one frame to initialise.
            await Awaitable.NextFrameAsync();
            
            CollectLoadRequirements();
            DebugLoadingRequirementsCollected(m_Loaders.Count);

            foreach (var loader in m_Loaders)
                DebugLoadingLoaderDiscovered(loader);

            foreach (var loader in m_Loaders)
            {
                DebugLoadingLoaderStarted(loader);
                await loader.LoadBeforePlayAsync();
                DebugLoadingLoaderFinished(loader);

                if (loader.HasLoadFailed)
                {
                    Fail(loader.LoadingStatus);
                    return;
                }
            }

            // A scene held at 90% by activateOnLoad: false blocks Unity's async queue,
            // including Addressables asset loads performed by the preload requirements.
            // Finish those requirements before starting the deferred level load.
            DebugLoadingScene(levelScene.Name);
            var levelLoadAttempt = await LoadSceneAsync(levelScene, activateOnLoad: false);
            if (!levelLoadAttempt.loaded)
                return;

            DebugLoadingSceneLoaded(levelScene.Name);
            await levelLoadAttempt.scene.ActivateAsync();
            DebugLoadingSceneActivated(levelScene.Name);

            DebugLoadingComplete();

            SceneManager.SetActiveScene(levelScene.LoadedScene);

            await SceneManager.UnloadSceneAsync(gameObject.scene);
        }

        private async Awaitable<(bool loaded, SceneInstance scene)> LoadSceneAsync(
            SceneReference sceneReference,
            bool activateOnLoad)
        {
            if (sceneReference.TryGetAddress(out _) || Application.isEditor)
            {
                return await LoadAddressablesSceneAsync(sceneReference, activateOnLoad);
            }

            return (false, default);
        }
        
        private async Awaitable<bool> LoadBuiltInSceneAsync(SceneReference sceneReference)
        {
            var operation = SceneManager.LoadSceneAsync(sceneReference.Path, LoadSceneMode.Additive);
            if (operation == null)
            {
                Fail($"Could not begin loading scene '{sceneReference.Name}'.");
                return false;
            }
            
            operation.allowSceneActivation = false;

            while (!operation.isDone)
                await Awaitable.NextFrameAsync();
            
            return true;
        }

        private async Awaitable<(bool loaded, SceneInstance Scene)> LoadAddressablesSceneAsync(
            SceneReference sceneReference,
            bool activateOnLoad)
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
                await Awaitable.NextFrameAsync();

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

        private void CollectLoadRequirements()
        {
            m_Loaders.Clear();

            var behaviours = FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include);

            foreach (var behaviour in behaviours)
            {
                if (behaviour is IMustLoadBeforePlay loader &&
                    behaviour.gameObject.scene.isLoaded)
                {
                    m_Loaders.Add(loader);
                }
            }
        }

        bool IsDontDestroyOnLoad(GameObject go)
        {
            return go.scene is { buildIndex: -1, name: "DontDestroyOnLoad" };
        }

        private void Fail(string error)
        {
            DebugLoadingFailed(error);
            Debug.LogError(error, this);
        }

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
