using CQC.Game.GameModes;
using System.Collections.Generic;
using CQC.Game.GameModes.Game.GameModes.Implementations;
using CQC.Game.Match;
using CQC.Game.Splitscreen;
using Eflatun.SceneReference;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Loading
{
    public sealed partial class GameStartupCoordinator
    {
        [SerializeField] private SceneReference splitScreenScene;
        [SerializeField, Tooltip("Timings and look of the match intro. Empty uses the built-in defaults.")]
        private CQC.Game.UI.MatchIntro.MatchIntroJuice matchIntroJuice;
        [SerializeField, Tooltip("Match-wide HUD every mode shares: the results screen played when the match ends.")]
        private GameObject matchResultsPrefab;
        [SerializeField, Tooltip("Per-player HUD every mode shares: the death screen and respawn countdown. Don't also " +
                                 "list it in a mode's player HUD prefabs.")]
        private GameObject deathScreenPrefab;
        [SerializeField, Tooltip("Per-player HUD every mode shares: the hold-to-show quick scoreboard.")]
        private GameObject quickScoreboardPrefab;

        private async Awaitable LoadGameAsync(GameLoadingParams loadingParams)
        {
            await Awaitable.MainThreadAsync();

            DebugLoadingStarted();
            SetLoadingState(LoadingState.PreparingGame);

            SetLoadingState(LoadingState.LoadingGameScene);
            if (!await LoadGameSceneAsync())
                return;

            if (!await LoadBeforePlayRequirementsAsync())
                return;

            if (loadingParams.Map == null || loadingParams.Map.Scene == null)
            {
                Fail("No map variant was selected.");
                return;
            }

            if (!await LoadUI(loadingParams.GameModeDescription.UIMode))
                return;

            var splitScreenLoad = await LoadSceneAsync(
                splitScreenScene, true, LoadingState.LoadingGameScene, splitScreenScene.Name);
            if (!splitScreenLoad.loaded)
                return;

            SetLoadingState(LoadingState.LoadingLevelScene, loadingParams.Map.DisplayName);
            if (!await LoadLevelSceneAsync(loadingParams.Map.Scene))
                return;

            // The level scene is now active, so its pre-baked gameplay content can
            // participate in the same loading contract before play begins.
            if (!await LoadBeforePlayRequirementsAsync())
                return;

            // The mode exists before the ships do: it decides how its combatants are spawned.
            var gameMode = loadingParams.GameModeImplementationPrefab;
            if (loadingParams.GameModeImplementationPrefab is IMustCreateRuntimeInstance mustCreate)
            {
                gameMode =
                    mustCreate.CreateRuntimeInstance(loadingParams.GameModeImplementationPrefab);
            }

            gameMode.ApplyRuleOverrides(loadingParams.RuleOverrides);

            // The match context must live in the level scene: made on demand it would land in this loading scene,
            // which unloads when loading completes and takes the rules' subscriptions with it.
            if (!MatchContext.HasInstance)
            {
                var contextObject = new GameObject(nameof(MatchContext));
                SceneManager.MoveGameObjectToScene(contextObject, loadingParams.Map.Scene.LoadedScene);
                contextObject.AddComponent<MatchContext>();
            }

            if (!await SpawnPlayerShipsAsync(loadingParams, loadingParams.Map.Scene.LoadedScene, gameMode.SpawnBehaviour))
                return;

            SetLoadingState(LoadingState.PreparingGameMode, loadingParams.GameModeDescription.Name);
            await gameMode.PrepareGameMode();

            // The intro starts revealing the arena while the loading screen fades off.
            BeginMatch(loadingParams, gameMode, loadingParams.Map.Scene.LoadedScene);

            await CompleteLoadingAsync(loadingParams.Map.Scene);
        }

        private void BeginMatch(GameLoadingParams loadingParams, IGameModeImplementation gameMode, Scene levelScene)
        {
            // The runner must live in the level scene: this loading scene unloads as soon as loading completes.
            var runner = FindAnyObjectByType<MatchRunner>(FindObjectsInactive.Include);
            if (runner == null)
            {
                var runnerObject = new GameObject(nameof(MatchRunner));
                SceneManager.MoveGameObjectToScene(runnerObject, levelScene);
                runner = runnerObject.AddComponent<MatchRunner>();
            }

            var hudRoots = new List<GameObject>();
            var hudRootsByPlayer = new Dictionary<global::Game.Player.IPlayer, Transform>();
            var controllers = FindObjectsByType<SplitscreenController>(FindObjectsInactive.Include);
            foreach (var player in loadingParams.Players)
            {
                foreach (var controller in controllers)
                {
                    if (controller.GetUIForPlayer<SplitscreenPlayerUI>(player, out var hud) && hud != null)
                    {
                        hudRoots.Add(hud.gameObject);
                        hudRootsByPlayer[player] = hud.transform;
                    }
                }
            }

            runner.Begin(new MatchStartInfo
            {
                GameMode = gameMode,
                Description = loadingParams.GameModeDescription,
                Players = loadingParams.Players,
                ShipsByPlayer = m_PlayerShipsByPlayer,
                BotShips = m_BotShips,
                CamerasByPlayer = m_PlayerCamerasByPlayer,
                HudRoots = hudRoots,
                IntroJuice = matchIntroJuice,
                LoadingScene = gameObject.scene,
            });

            // Per-player HUDs sit under the HUD roots, so the intro hides them until GO like the rest of the HUD.
            CQC.Game.UI.GameModeHud.GameModeHudSpawner.Spawn(runner, hudRootsByPlayer, levelScene);
            CQC.Game.UI.GameModeHud.GameModeHudSpawner.SpawnPlayerHud(deathScreenPrefab, runner, hudRootsByPlayer);
            CQC.Game.UI.GameModeHud.GameModeHudSpawner.SpawnPlayerHud(quickScoreboardPrefab, runner, hudRootsByPlayer);
            CQC.Game.UI.GameModeHud.GameModeHudSpawner.SpawnMatchHud(matchResultsPrefab, runner, levelScene);
        }

        private async Awaitable<bool> LoadGameSceneAsync()
        {
            DebugLoadingScene(GameScene.Name);
            var loadAttempt = await LoadSceneAsync(GameScene, activateOnLoad: true, LoadingState.LoadingGameScene, GameScene.Name);
            if (!loadAttempt.loaded)
                return false;

            DebugLoadingSceneLoaded(GameScene.Name);
            DebugLoadingSceneActivated(GameScene.Name);
            SetLoadingState(LoadingState.PreparingLoadRequirements);

            // Give newly loaded scene objects one frame to initialise.
            await Awaitable.NextFrameAsync();
            return true;
        }

        private async Awaitable<bool> LoadBeforePlayRequirementsAsync()
        {
            SetLoadingState(LoadingState.PreparingLoadRequirements);
            CollectLoadRequirements();
            DebugLoadingRequirementsCollected(m_Loaders.Count);

            foreach (var loader in m_Loaders)
                DebugLoadingLoaderDiscovered(loader);

            // Schedule worker-thread preparation as one batch. By the time the
            // coordinator reaches later loaders, their jobs have already been
            // running alongside earlier main-thread completion work.
            for (var i = 0; i < m_Loaders.Count; i++)
            {
                if (!m_Loaders[i].IsLoaded &&
                    m_Loaders[i] is IBatchedLoadBeforePlay batchedLoader)
                {
                    batchedLoader.ScheduleLoadBeforePlay();
                }
            }

            for (var i = 0; i < m_Loaders.Count; i++)
            {
                var loader = m_Loaders[i];
                if (loader.IsLoaded)
                    continue;

                DebugLoadingLoaderStarted(loader);
                SetLoadingState(LoadingState.PreparingLoadRequirements, i / (float)m_Loaders.Count, loader.LoadingStatus);
                if (loader is IBatchedLoadBeforePlay batchedLoader)
                    await batchedLoader.CompleteLoadBeforePlayAsync();
                else
                    await loader.LoadBeforePlayAsync();
                DebugLoadingLoaderFinished(loader);
                SetLoadingState(LoadingState.PreparingLoadRequirements, (i + 1) / (float)m_Loaders.Count, loader.LoadingStatus);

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
            var loadAttempt = await LoadSceneAsync(levelScene, activateOnLoad: false, LoadingState.LoadingLevelScene, levelScene.Name);
            if (!loadAttempt.loaded)
                return false;

            DebugLoadingSceneLoaded(levelScene.Name);
            SetLoadingState(LoadingState.ActivatingLevelScene, levelScene.Name);
            if (loadAttempt.scene.Scene.IsValid())
                await loadAttempt.scene.ActivateAsync();
            DebugLoadingSceneActivated(levelScene.Name);
            return true;
        }



        private async Awaitable CompleteLoadingAsync(SceneReference levelScene)
        {
            SetLoadingState(LoadingState.Complete);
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
