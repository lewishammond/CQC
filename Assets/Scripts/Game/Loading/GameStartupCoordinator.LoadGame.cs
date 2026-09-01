using Eflatun.SceneReference;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        private async Awaitable LoadGameAsync(GameLoadingParams loadingParams)
        {
            await Awaitable.MainThreadAsync();

            DebugLoadingStarted();
            SetLoadingState(0f, "Preparing game");

            SetLoadingState(0.05f, $"Loading scene: {GameScene.Name}");
            if (!await LoadGameSceneAsync())
                return;

            if (!await LoadBeforePlayRequirementsAsync())
                return;

            if (loadingParams.Map == null || loadingParams.Map.Scene == null)
            {
                Fail("No map variant was selected.");
                return;
            }

            SetLoadingState(0.7f, $"Loading scene: {loadingParams.Map.Scene.Name}");
            if (!await LoadLevelSceneAsync(loadingParams.Map.Scene))
                return;

            await CompleteLoadingAsync(loadingParams.Map.Scene);
        }

        private async Awaitable<bool> LoadGameSceneAsync()
        {
            DebugLoadingScene(GameScene.Name);
            var loadAttempt = await LoadSceneAsync(GameScene, activateOnLoad: true, 0.05f, 0.3f);
            if (!loadAttempt.loaded)
                return false;

            DebugLoadingSceneLoaded(GameScene.Name);
            DebugLoadingSceneActivated(GameScene.Name);
            SetLoadingState(0.3f, "Preparing loading requirements");

            // Give newly loaded scene objects one frame to initialise.
            await Awaitable.NextFrameAsync();
            return true;
        }

        private async Awaitable<bool> LoadBeforePlayRequirementsAsync()
        {
            CollectLoadRequirements();
            DebugLoadingRequirementsCollected(m_Loaders.Count);

            foreach (var loader in m_Loaders)
                DebugLoadingLoaderDiscovered(loader);

            for (var i = 0; i < m_Loaders.Count; i++)
            {
                var loader = m_Loaders[i];
                DebugLoadingLoaderStarted(loader);
                SetLoadingState(0.3f + 0.4f * (i / (float)m_Loaders.Count), loader.LoadingStatus);
                await loader.LoadBeforePlayAsync();
                DebugLoadingLoaderFinished(loader);
                SetLoadingState(0.3f + 0.4f * ((i + 1) / (float)m_Loaders.Count), loader.LoadingStatus);

                if (loader.HasLoadFailed)
                {
                    Fail(loader.LoadingStatus);
                    return false;
                }
            }

            SetLoadingState(0.7f, "Loading level");
            return true;
        }

        private async Awaitable<bool> LoadLevelSceneAsync(SceneReference levelScene)
        {
            DebugLoadingScene(levelScene.Name);
            var loadAttempt = await LoadSceneAsync(levelScene, activateOnLoad: false, 0.7f, 0.9f);
            if (!loadAttempt.loaded)
                return false;

            DebugLoadingSceneLoaded(levelScene.Name);
            SetLoadingState(0.9f, $"Activating scene: {levelScene.Name}");
            await loadAttempt.scene.ActivateAsync();
            DebugLoadingSceneActivated(levelScene.Name);
            return true;
        }

        private async Awaitable CompleteLoadingAsync(SceneReference levelScene)
        {
            SetLoadingState(1f, "Loading complete");
            DebugLoadingComplete();
            IsLoading = false;

            // Give the loading scene's CanvasGroup time to fade away before unloading it.
            var fadeOutUntil = Time.unscaledTime + 0.35f;
            while (Time.unscaledTime < fadeOutUntil)
                await Awaitable.NextFrameAsync();

            SceneManager.SetActiveScene(levelScene.LoadedScene);
            await SceneManager.UnloadSceneAsync(gameObject.scene);
        }
    }
}
