using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Loading.UI.SceneReference;
using Eflatun.SceneReference;
using UnityEngine;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        [SerializeField] private UIFlagSceneReference uiScenes;

        private async Awaitable<bool> LoadUI(IGameModeDescription.UIFlags uiFlags)
        {
            if (uiScenes == null)
                return true;

            HashSet<SceneReference> scenesToLoad = new();

            if (uiScenes.AlwaysLoadScenes != null)
            {
                foreach (var uiScene in uiScenes.AlwaysLoadScenes)
                {
                    var loadAttempt = await LoadSceneAsync(
                        uiScene, true, LoadingState.LoadingUIScene, uiScene.Name);
                    if (!loadAttempt.loaded)
                        return false;
                }
            }


            foreach (var (flag, scenes) in uiScenes.FlagToScene)
            {
                if (uiFlags.HasFlag(flag))
                    scenesToLoad.UnionWith(scenes);
            }

            return await LoadUIScenesAsync(scenesToLoad);
        }

        private async Awaitable<bool> LoadUIScenesAsync(HashSet<SceneReference> uiScenes)
        {
            foreach (var scene in uiScenes)
            {
                DebugLoadingScene(scene.Name);
                var loadAttempt = await LoadSceneAsync(scene, activateOnLoad: false, LoadingState.LoadingUIScene, null);
                if (!loadAttempt.loaded)
                    return false;

                DebugLoadingSceneLoaded(scene.Name);
                SetLoadingState(LoadingState.LoadingUIScene);
                await loadAttempt.scene.ActivateAsync();
                DebugLoadingSceneActivated(scene.Name);
            }

            return true;
        }
    }
}
