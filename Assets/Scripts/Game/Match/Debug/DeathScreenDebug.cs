using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.MatchSpawning;
using CQC.Game.Physics;
using CQC.Game.Ship;
using CQC.Game.Splitscreen;
using CQC.Game.UI.GameModeHud;
using Eflatun.SceneReference;
using Game.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CQC.Game.Match.Debug
{
    /// <summary>
    /// Runs a real match on the real game, split-screen and level scenes, so the death screen looks exactly as in game,
    /// including the ship's death explosion and respawn. On Play, P1 is killed straight away (and again after each
    /// respawn); keys on screen kill ships by hand. Edit DeathScreenPlayerHud.prefab and PlayerDeathScreen.cs, then press
    /// Play again to see the changes.
    /// </summary>
    public sealed class DeathScreenDebug : MonoBehaviour
    {
        private const float LethalDamage = 1_000_000f;

        [Header("Scenes")]
        [SerializeField] private SceneReference gameScene;
        [SerializeField] private SceneReference splitScreenScene;
        [SerializeField, Tooltip("Level with a StartingSpawner per player.")]
        private SceneReference levelScene;

        [Header("Match")]
        [SerializeField, Tooltip("The mode the match plays.")]
        private GameModeDescription mode;
        [SerializeField, Tooltip("The death screen every mode shares (DeathScreenPlayerHud.prefab), spawned per player.")]
        private GameObject deathScreenPrefab;
        [SerializeField] private AbstractGameModeImplementation modeImplementation;
        [SerializeField, Range(1, 4)] private int playerCount = 2;
        [SerializeField] private GameObject shipPrefab;
        [SerializeField] private string[] callsigns = { "POO", "ACE", "ZAP", "MAX" };
        [SerializeField, Tooltip("Skip the mode card and countdown so the match starts at once.")]
        private bool skipIntro = true;

        [Header("Auto Kill")]
        [SerializeField, Tooltip("Kill P1 (shot by P2) as soon as the match starts.")]
        private bool killOnStart = true;
        [SerializeField, Min(0f), Tooltip("Seconds after the match starts before the first kill.")]
        private float firstKillDelay = 1f;
        [SerializeField, Min(0f), Tooltip("Kill P1 again this many seconds after each respawn. 0 kills only once.")]
        private float repeatAfterRespawn = 2f;

        [Header("Respawn")]
        [SerializeField, Range(0f, 10f), Tooltip("Seconds from death to respawn. 0 = instant (no death screen).")]
        private float respawnSeconds = 3f;
        [SerializeField, Tooltip("Start with ships out for good after one death. Toggle in play with O.")]
        private bool oneLife;

        private readonly List<DebugPlayer> m_Players = new();
        private readonly List<ShipLifecycle> m_Ships = new();
        private DebugGameMode m_GameMode;
        private MatchRunner m_Runner;
        private MatchContext m_Context;
        private bool m_Ready;

        private async Awaitable Start()
        {
            try
            {
                await DevScenes.LoadGameAsync(gameScene, splitScreenScene, levelScene, destroyCancellationToken);
                Scene level = SceneManager.GetActiveScene();
                await StartMatchAsync(level);
                m_Ready = true;
                if (killOnStart)
                    await AutoKillAsync();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                UnityEngine.Debug.LogException(exception, this);
            }
        }

        // Kills P1 once the match is under way, then again after every respawn, so death, death screen and respawn loop.
        private async Awaitable AutoKillAsync()
        {
            while (!m_Runner.IsRunning)
                await Awaitable.NextFrameAsync(destroyCancellationToken);
            await Awaitable.WaitForSecondsAsync(firstKillDelay, destroyCancellationToken);
            Kill(0, 1);

            while (repeatAfterRespawn > 0f && m_Runner.IsRunning)
            {
                await Awaitable.NextFrameAsync(destroyCancellationToken);
                if (m_Ships[0] == null || !m_Ships[0].IsAlive)
                    continue;
                await Awaitable.WaitForSecondsAsync(repeatAfterRespawn, destroyCancellationToken);
                Kill(0, 1);
            }
        }

        private async Awaitable StartMatchAsync(Scene level)
        {
            if (mode == null || modeImplementation == null || shipPrefab == null)
                throw new InvalidOperationException($"{name}: assign the mode, its implementation and a ship prefab.");

            // The same steps as the loading coordinator, minus menus and bots.
            var implementation = modeImplementation.CreateRuntimeInstance(modeImplementation);
            var overrides = new MatchRuleOverrides();
            overrides.Set(RespawnTimeRule.SettingId, respawnSeconds);
            implementation.ApplyRuleOverrides(overrides);
            m_GameMode = new DebugGameMode(implementation) { OneLife = oneLife, SkipIntro = skipIntro };

            var contextObject = new GameObject(nameof(MatchContext));
            SceneManager.MoveGameObjectToScene(contextObject, level);
            var context = m_Context = contextObject.AddComponent<MatchContext>();

            var shipsByPlayer = new Dictionary<IPlayer, GameObject>();
            SpawnShips(level, context, shipsByPlayer);
            var (cameras, hudRoots, hudRootsByPlayer) = SetUpSplitScreen(shipsByPlayer);

            await m_GameMode.PrepareGameMode();

            var runnerObject = new GameObject(nameof(MatchRunner));
            SceneManager.MoveGameObjectToScene(runnerObject, level);
            m_Runner = runnerObject.AddComponent<MatchRunner>();
            m_Runner.Begin(new MatchStartInfo
            {
                GameMode = m_GameMode,
                Description = mode,
                Players = m_Players,
                ShipsByPlayer = shipsByPlayer,
                CamerasByPlayer = cameras,
                HudRoots = hudRoots,
            });
            GameModeHudSpawner.Spawn(m_Runner, hudRootsByPlayer, level);
            GameModeHudSpawner.SpawnPlayerHud(deathScreenPrefab, m_Runner, hudRootsByPlayer);
        }

        private void SpawnShips(Scene level, MatchContext context, Dictionary<IPlayer, GameObject> shipsByPlayer)
        {
            var spawners = DevScenes.FindStartingSpawners();
            for (int id = 1; id <= playerCount; id++)
            {
                var player = new DebugPlayer(id)
                {
                    PilotName = callsigns != null && callsigns.Length >= id ? callsigns[id - 1] : string.Empty,
                };
                m_Players.Add(player);
                context.RegisterScoreable(id, player);

                // Set up like ShipFactory does: inactive while the lifecycle rig goes on.
                var ship = Instantiate(shipPrefab);
                ship.SetActive(false);
                ship.name = $"{shipPrefab.name} (P{id})";
                SceneManager.MoveGameObjectToScene(ship, level);
                ShipLifecycleRig.Install(ship);
                ShipOwner.Assign(ship, id);
                player.SpawnedShip = ship;
                foreach (var spawner in spawners)
                {
                    if (spawner.IsStartingSpawnerForPlayer(player))
                    {
                        spawner.SpawnShipStarting(ship);
                        break;
                    }
                }

                ship.SetActive(true);
                shipsByPlayer[player] = ship;
                m_Ships.Add(ship.GetComponent<ShipLifecycle>());
            }
        }

        private (Dictionary<IPlayer, SplitscreenCamera>, List<GameObject>, Dictionary<IPlayer, Transform>) SetUpSplitScreen(
            Dictionary<IPlayer, GameObject> shipsByPlayer)
        {
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if (behaviour is Loading.IRequiresPlayerCountSetup countSetup)
                    countSetup.SetupForPlayers(playerCount);
                if (behaviour is IRequiresUIFlagsSetup flagsSetup)
                    flagsSetup.SetupForUIFlags(mode.UIMode);
            }

            var controllers = FindObjectsByType<SplitscreenController>(FindObjectsInactive.Include);
            foreach (var controller in controllers)
                controller.SetupForPlayers(m_Players);

            var cameras = new Dictionary<IPlayer, SplitscreenCamera>();
            var hudRoots = new List<GameObject>();
            var hudRootsByPlayer = new Dictionary<IPlayer, Transform>();
            foreach (var player in m_Players)
            {
                foreach (var controller in controllers)
                {
                    if (controller.GetCameraForPlayer(player, out SplitscreenCamera camera) && camera != null)
                    {
                        camera.SetShipTarget(shipsByPlayer[player].transform);
                        cameras[player] = camera;
                    }
                    if (controller.GetUIForPlayer<SplitscreenPlayerUI>(player, out var hud) && hud != null)
                    {
                        hudRoots.Add(hud.gameObject);
                        hudRootsByPlayer[player] = hud.transform;
                    }
                }
            }

            return (cameras, hudRoots, hudRootsByPlayer);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (!m_Ready || keyboard == null || !m_Runner.IsRunning)
                return;

            if (keyboard.digit1Key.wasPressedThisFrame)
                Kill(0, 1);
            if (keyboard.digit2Key.wasPressedThisFrame)
                Kill(1, 0);
            if (keyboard.digit3Key.wasPressedThisFrame)
                Kill(0, -1);
            if (keyboard.oKey.wasPressedThisFrame)
                m_GameMode.OneLife = !m_GameMode.OneLife;
            if (keyboard.vKey.wasPressedThisFrame)
                ReviveAll();
        }

        // Kills ship victim with killer's guns; killer -1 is a crash with nobody to blame.
        private void Kill(int victim, int killer)
        {
            if (victim >= m_Ships.Count || m_Ships[victim] == null || !m_Ships[victim].IsAlive)
                return;

            ShipHealth health = m_Ships[victim].Health;
            GameObject instigator = killer >= 0 && killer < m_Ships.Count ? m_Ships[killer].gameObject : null;
            Vector2 from = instigator != null ? (Vector2)instigator.transform.position : (Vector2)health.transform.position + Vector2.left;
            Vector2 direction = ((Vector2)health.transform.position - from).normalized;
            health.ApplyDamage(LethalDamage, instigator != null ? ImpactSource.Bullet : ImpactSource.Wall,
                health.transform.position, direction, instigator);
        }

        // Brings back ships that are out for good, so the one-life screen can be tried again.
        private void ReviveAll()
        {
            var spawners = DevScenes.FindStartingSpawners();
            for (int i = 0; i < m_Ships.Count; i++)
            {
                var ship = m_Ships[i];
                if (ship == null || ship.IsAlive)
                    continue;
                foreach (var spawner in spawners)
                {
                    if (spawner.IsStartingSpawnerForPlayer(m_Players[i]) && spawner is ShipSpawner.ShipSpawner place)
                    {
                        ship.Respawn(place.Position, place.HeadingDegrees, 1.5f);
                        m_Context.RaiseShipRespawned(m_Players[i].PlayerID);
                        break;
                    }
                }
            }
        }

        // Debug overlay, exempt from the UI style guide.
        private void OnGUI()
        {
            if (!m_Ready)
                return;
            string life = m_GameMode.OneLife ? "ONE LIFE (no respawn)" : $"respawn after {respawnSeconds:0.#}s";
            GUI.Label(new Rect(12f, Screen.height - 40f, 900f, 30f),
                $"1: P2 kills P1   2: P1 kills P2   3: P1 crashes   O: toggle one life [{life}]   V: revive all");
        }

        /// <summary>The real mode in every way except it never ends and can switch to one life on the fly.</summary>
        private sealed class DebugGameMode : IGameModeImplementation, IMatchRespawnBehaviour
        {
            private readonly IGameModeImplementation m_Inner;

            public bool OneLife;
            public bool SkipIntro;
            private readonly MatchIntroRule m_NoIntro = new(false, false, false, 1);

            public DebugGameMode(IGameModeImplementation inner) => m_Inner = inner;

            public void ApplyRuleOverrides(MatchRuleOverrides overrides) => m_Inner.ApplyRuleOverrides(overrides);
            public IMatchSpawnBehaviour SpawnBehaviour => m_Inner.SpawnBehaviour;
            public IMatchRespawnBehaviour RespawnBehaviour => this;
            public Awaitable PrepareGameMode() => m_Inner.PrepareGameMode();
            public MatchIntroRule IntroRule => SkipIntro ? m_NoIntro : m_Inner.IntroRule;
            public IScoreboard Scoreboard => m_Inner.Scoreboard;
            public bool IsMatchStarted => m_Inner.IsMatchStarted;
            public bool TryGetRule<T>(out T rule) where T : class, IMatchRule => m_Inner.TryGetRule(out rule);
            public void StartMatch() => m_Inner.StartMatch();
            public bool ShouldEndMatch() => false;
            public void TickGameMode() => m_Inner.TickGameMode();
            public void EndGameMode() => m_Inner.EndGameMode();

            public RespawnPlan Plan(in RespawnRequest request) =>
                OneLife ? RespawnPlan.Never : m_Inner.RespawnBehaviour.Plan(request);

            public bool TrySelectPoint(in RespawnRequest request, out RespawnPoint point) =>
                m_Inner.RespawnBehaviour.TrySelectPoint(request, out point);
        }
    }
}
