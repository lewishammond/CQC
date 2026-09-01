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

            if (!await LoadGameSceneAsync())
                return;

            if (!await LoadBeforePlayRequirementsAsync())
                return;

            if (loadingParams.Map == null || loadingParams.Map.Scene == null)
            {
                Fail("No map variant was selected.");
                return;
            }

            if (!await LoadLevelSceneAsync(loadingParams.Map.Scene))
                return;

            await CompleteLoadingAsync(loadingParams.Map.Scene);
        }

        private async Awaitable<bool> LoadGameSceneAsync()
        {
            DebugLoadingScene(GameScene.Name);
            var loadAttempt = await LoadSceneAsync(GameScene, activateOnLoad: true);
            if (!loadAttempt.loaded)
                return false;

            DebugLoadingSceneLoaded(GameScene.Name);
            DebugLoadingSceneActivated(GameScene.Name);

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

            foreach (var loader in m_Loaders)
            {
                DebugLoadingLoaderStarted(loader);
                await loader.LoadBeforePlayAsync();
                DebugLoadingLoaderFinished(loader);

                if (loader.HasLoadFailed)
                {
                    Fail(loader.LoadingStatus);
                    return false;
                }
            }

            return true;
        }

        private async Awaitable<bool> LoadLevelSceneAsync(SceneReference levelScene)
        {
            DebugLoadingScene(levelScene.Name);
            var loadAttempt = await LoadSceneAsync(levelScene, activateOnLoad: false);
            if (!loadAttempt.loaded)
                return false;

            DebugLoadingSceneLoaded(levelScene.Name);
            await loadAttempt.scene.ActivateAsync();
            DebugLoadingSceneActivated(levelScene.Name);
            return true;
        }

        private async Awaitable CompleteLoadingAsync(SceneReference levelScene)
        {
            DebugLoadingComplete();

            SceneManager.SetActiveScene(levelScene.LoadedScene);
            await SceneManager.UnloadSceneAsync(gameObject.scene);
        }
    }
}
