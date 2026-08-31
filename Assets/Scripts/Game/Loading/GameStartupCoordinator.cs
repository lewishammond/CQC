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

            SceneReference[] scenesToLoad = new[] { GameScene, levelScene };

            SceneInstance[] scenes = new SceneInstance[scenesToLoad.Length];
            for (var index = 0; index < scenesToLoad.Length; index++)
            {
                var sceneReference = scenesToLoad[index];
                DebugLoadingScene(sceneReference.Name);

                var loadAttempt = await LoadSceneAsync(sceneReference);
                if (!loadAttempt.loaded)
                    return;

                scenes[index] = loadAttempt.scene;
                DebugLoadingSceneLoaded(sceneReference.Name);
            }

            for (var index = 0; index < scenes.Length; index++)
            {
                await scenes[index].ActivateAsync();
                DebugLoadingSceneActivated(scenesToLoad[index].Name);
            }
            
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

            DebugLoadingComplete();

            SceneManager.SetActiveScene(levelScene.LoadedScene);

            await SceneManager.UnloadSceneAsync(gameObject.scene);
        }

        private async Awaitable<(bool loaded, SceneInstance scene)> LoadSceneAsync(SceneReference sceneReference)
        {
            if (sceneReference.TryGetAddress(out _) || Application.isEditor)
            {
                return await LoadAddressablesSceneAsync(sceneReference);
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

        private async Awaitable<(bool loaded, SceneInstance Scene)> LoadAddressablesSceneAsync(SceneReference sceneReference)
        {
            var operation = Addressables.LoadSceneAsync(sceneReference.Address, LoadSceneMode.Additive, false);
            if (!operation.IsValid())
            {
                Fail($"Could not begin loading scene '{sceneReference.Name}'.");
                return (false, default);
            }

            while (!operation.IsDone)
                await Awaitable.NextFrameAsync();
            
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
    }
}
