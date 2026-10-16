using System;
using System.Collections.Generic;
using System.Threading;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Loading;
using CQC.Game.Localization;
using CQC.Game.Ship;
using CQC.Game.ShipSpawner;
using CQC.Game.Splitscreen;
using CQC.Game.UI.MatchIntro;
using Eflatun.SceneReference;
using Game.Player;
using Unity.PlatformToolkit;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using UnityEngine.SceneManagement;

namespace CQC.Game.Match.Debug
{
    /// <summary>
    /// Plays the match intro on the real game, split-screen and level scenes without menus, loading or a match.
    /// Press Play in the debug scene, then R (or the context menu) to replay. Edit the juice asset while it runs.
    /// </summary>
    public sealed class MatchIntroDebug : MonoBehaviour
    {
        [Header("Scenes")]
        [SerializeField] private SceneReference gameScene;
        [SerializeField] private SceneReference splitScreenScene;
        [SerializeField, Tooltip("Level with a StartingSpawner per player.")]
        private SceneReference levelScene;

        [Header("Match")]
        [SerializeField, Range(1, 4)] private int playerCount = 2;
        [SerializeField] private GameObject shipPrefab;
        [SerializeField] private string[] callsigns = { "POO", "ACE", "ZAP", "MAX" };
        [SerializeField, Tooltip("Name, objective, theme colour and HUD flags.")]
        private GameModeDescription mode;
        [SerializeField, Tooltip("The intro rule to test, standing in for the mode's own.")]
        private MatchIntroRule introRule = new();

        [Header("Playback")]
        [SerializeField] private MatchIntroSequence sequence;
        [SerializeField, Tooltip("Let the ships fly after GO.")]
        private bool unlockControlsOnGo = true;
        [SerializeField, Tooltip("Replay automatically this many seconds after each intro ends. 0 to wait for R.")]
        [Min(0f)] private float autoReplayDelay;

        private readonly List<IPlayer> m_Players = new();
        private readonly List<GameObject> m_Ships = new();
        private readonly List<ShipActivation> m_Activations = new();
        private readonly List<MatchIntroShip> m_IntroShips = new();
        private readonly List<GameObject> m_HudRoots = new();
        private CancellationTokenSource m_PlayCancellation;
        private bool m_Ready;

        private async Awaitable Start()
        {
            try
            {
                // One-shot override so tooling can try other player counts without editing the scene.
                const string PlayerCountOverride = "CQC.IntroDebug.PlayerCount";
                int overrideCount = UnityEditor.SessionState.GetInt(PlayerCountOverride, 0);
                if (overrideCount > 0)
                {
                    playerCount = Mathf.Clamp(overrideCount, 1, 4);
                    UnityEditor.SessionState.EraseInt(PlayerCountOverride);
                }

                // Same order as the loading coordinator: shared scenes and their pools first, then the level.
                await LoadSceneAsync(gameScene, destroyCancellationToken);
                await LoadSceneAsync(splitScreenScene, destroyCancellationToken);
                await LoadBeforePlayAsync();
                await LoadSceneAsync(levelScene, destroyCancellationToken);
                SceneManager.SetActiveScene(SceneManager.GetSceneByPath(levelScene.Path));
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                await LoadBeforePlayAsync();
                SetUpPlayers();
                m_Ready = true;
                Replay();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogException(exception, this);
            }
        }

        private void Update()
        {
            if (m_Ready && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                Replay();
        }

        [ContextMenu("Replay Intro")]
        public void Replay()
        {
            if (!m_Ready)
                return;

            m_PlayCancellation?.Cancel();
            m_PlayCancellation?.Dispose();
            m_PlayCancellation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            _ = PlayAsync(m_PlayCancellation.Token);
        }

        private async Awaitable PlayAsync(CancellationToken cancellationToken)
        {
            try
            {
                // Let a cancelled run tear down before the next one builds its overlay.
                do
                    await Awaitable.NextFrameAsync(cancellationToken);
                while (sequence.IsPlaying);
                ResetShips();

                var request = new MatchIntroRequest
                {
                    Ships = m_IntroShips,
                    Rule = introRule,
                    ModeName = mode != null ? mode.Name : string.Empty,
                    Objective = mode != null ? mode.WinCondition : string.Empty,
                    ThemeColor = mode != null ? mode.ThemeColor : UI.Palette.Superficial35Palette.Cyan,
                    ModeIcon = mode != null ? mode.Icon : null,
                    HudRoots = m_HudRoots,
                };
                await sequence.PlayAsync(request, OnGo, cancellationToken);

                if (autoReplayDelay > 0f)
                {
                    await Awaitable.WaitForSecondsAsync(autoReplayDelay, cancellationToken);
                    Replay();
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void OnGo()
        {
            if (!unlockControlsOnGo)
                return;
            foreach (var activation in m_Activations)
                activation.ActivateControls(true);
        }

        private void ResetShips()
        {
            var spawners = FindStartingSpawners();
            for (int i = 0; i < m_Ships.Count; i++)
            {
                m_Activations[i].ActivateControls(false);
                m_Activations[i].ActivateVisuals(true);
                foreach (var spawner in spawners)
                {
                    if (spawner.IsStartingSpawnerForPlayer(m_Players[i]))
                    {
                        spawner.SpawnShipStarting(m_Ships[i]);
                        break;
                    }
                }
            }
        }

        private async Awaitable LoadSceneAsync(SceneReference scene, CancellationToken cancellationToken)
        {
            if (scene == null || scene.UnsafeReason != SceneReferenceUnsafeReason.None)
                throw new InvalidOperationException($"{name}: assign the game, split-screen and level scenes.");

            var operation = EditorSceneManager.LoadSceneAsyncInPlayMode(scene.Path,
                new LoadSceneParameters(LoadSceneMode.Additive));
            while (!operation.isDone)
                await Awaitable.NextFrameAsync(cancellationToken);
        }

        private static async Awaitable LoadBeforePlayAsync()
        {
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (behaviour is IMustLoadBeforePlay loader && !loader.IsLoaded)
                    await loader.LoadBeforePlayAsync();
            }
        }

        private void SetUpPlayers()
        {
            if (shipPrefab == null)
                throw new InvalidOperationException($"{name}: assign a ship prefab.");

            var spawners = FindStartingSpawners();
            for (int id = 1; id <= playerCount; id++)
            {
                var player = new DebugPlayer(id)
                {
                    PilotName = callsigns != null && callsigns.Length >= id ? callsigns[id - 1] : string.Empty,
                };
                m_Players.Add(player);

                var ship = Instantiate(shipPrefab);
                ship.name = $"{shipPrefab.name} (P{id})";
                SceneManager.MoveGameObjectToScene(ship, SceneManager.GetActiveScene());
                player.SpawnedShip = ship;
                bool placed = false;
                foreach (var spawner in spawners)
                {
                    if (spawner.IsStartingSpawnerForPlayer(player))
                    {
                        spawner.SpawnShipStarting(ship);
                        placed = true;
                        break;
                    }
                }
                if (!placed)
                    UnityEngine.Debug.LogWarning($"{name}: no StartingSpawner for player {id} in the level.", this);

                var activation = ship.GetComponentInChildren<ShipActivation>(true);
                activation.ActivateControls(false);
                m_Ships.Add(ship);
                m_Activations.Add(activation);
            }

            var uiFlags = mode != null ? mode.UIMode : default;
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (behaviour is IRequiresPlayerCountSetup countSetup)
                    countSetup.SetupForPlayers(playerCount);
                if (behaviour is IRequiresUIFlagsSetup flagsSetup)
                    flagsSetup.SetupForUIFlags(uiFlags);
            }

            var controllers = FindObjectsByType<SplitscreenController>(FindObjectsInactive.Include);
            foreach (var controller in controllers)
                controller.SetupForPlayers(m_Players);

            for (int i = 0; i < m_Players.Count; i++)
            {
                SplitscreenCamera camera = null;
                foreach (var controller in controllers)
                {
                    if (controller.GetCameraForPlayer(m_Players[i], out camera))
                        break;
                }
                if (camera != null)
                    camera.SetShipTarget(m_Ships[i].transform);

                foreach (var controller in controllers)
                {
                    if (controller.GetUIForPlayer<SplitscreenPlayerUI>(m_Players[i], out var hud) && hud != null)
                        m_HudRoots.Add(hud.gameObject);
                }

                m_IntroShips.Add(new MatchIntroShip
                {
                    Info = new MatchIntroParticipant(m_Ships[i].transform,
                        TextTables.Ui("Intro.PlayerTag", m_Players[i].PlayerID), m_Players[i].PilotName,
                        m_Players[i].PlayerColor),
                    VisualsRoot = m_Activations[i].VisualsRoot,
                    Camera = camera,
                });
            }
        }

        private static List<IStartingSpawner> FindStartingSpawners()
        {
            var spawners = new List<IStartingSpawner>();
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude))
            {
                if (behaviour is IStartingSpawner spawner)
                    spawners.Add(spawner);
            }
            return spawners;
        }

        // Real players compare by input user, so inputless stand-ins need identity equality to get their own views.
        private sealed class DebugPlayer : IPlayer
        {
            public DebugPlayer(int playerID)
            {
                PlayerID = playerID;
                PlayerColor = PlayerColors.ForId(playerID);
            }

            public event Action PlayerInfoUpdated;
            public int PlayerID { get; private set; }
            public InputUser InputUser => default;
            public IAccount Account => null;
            public string PilotName { get; set; }
            public Color PlayerColor { get; set; }
            public GameObject SpawnedShip { get; set; }
            public CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }

            void IPlayer.SetPlayerID(int playerID)
            {
                PlayerID = playerID;
                PlayerInfoUpdated?.Invoke();
            }
        }

        private void OnDestroy()
        {
            m_PlayCancellation?.Cancel();
            m_PlayCancellation?.Dispose();
        }
    }
}
