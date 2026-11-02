using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Localization;
using CQC.Game.Ship;
using CQC.Game.UI.MatchIntro;
using CQC.Game.Utils.Singleton;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Match
{
    /// <summary>
    /// Owns a match once loading hands it over: plays the intro with ships visible but locked, starts the game mode
    /// on GO, unlocks controls, ticks the mode and ends it. Lives in the game scene so it outlives the loading scene.
    /// </summary>
    public sealed partial class MatchRunner : MonoBehaviourSingleton<MatchRunner, SceneScoped>
    {
        [SerializeField, Tooltip("Plays the intro. Added at runtime if missing.")]
        private MatchIntroSequence introSequence;

        [SerializeField, Tooltip("Spawn protection and respawn warning time. The mode decides whether, when and where.")]
        private ShipRespawnSettings respawn = new();

        private readonly List<ShipActivation> m_Ships = new();
        private IGameModeImplementation m_GameMode;
        private IGameModeDescription m_Description;
        private IReadOnlyCollection<IPlayer> m_Players;
        private IReadOnlyList<GameObject> m_HudRoots;
        private ShipDeathReporter m_DeathReporter;
        private ShipRespawnController m_RespawnController;
        private MatchContext m_Match;
        private IReadOnlyDictionary<IPlayer, Splitscreen.SplitscreenCamera> m_Cameras;
        private bool m_Ended;

        public event Action MatchStarted;
        public event Action MatchEnded;

        public bool IsIntroPlaying => introSequence != null && introSequence.IsPlaying;
        public bool IsRunning => m_GameMode != null && m_GameMode.IsMatchStarted && !m_Ended;
        public IGameModeImplementation GameMode => m_GameMode;
        /// <summary>The running mode's description; null before <see cref="Begin"/>.</summary>
        public IGameModeDescription Description => m_Description;
        /// <summary>Everyone in the match; null before <see cref="Begin"/>.</summary>
        public IReadOnlyCollection<IPlayer> Players => m_Players;
        /// <summary>The players' HUD roots, hidden during the intro and the results; null before <see cref="Begin"/>.</summary>
        public IReadOnlyList<GameObject> HudRoots => m_HudRoots;
        /// <summary>True once the match has ended; the scoreboard then holds the final scores.</summary>
        public bool HasEnded => m_Ended;

        /// <summary>Takes over the match. Ships must be spawned and the game mode prepared.</summary>
        public void Begin(MatchStartInfo info)
        {
            if (info == null)
                throw new ArgumentNullException(nameof(info));
            if (m_GameMode != null)
                throw new InvalidOperationException("A match is already running.");

            m_GameMode = info.GameMode ?? throw new ArgumentException("No game mode.", nameof(info));
            m_Description = info.Description;
            m_Players = info.Players;
            m_HudRoots = info.HudRoots;
            m_Cameras = info.CamerasByPlayer;
            m_Ended = false;
            _ = RunAsync(info);
        }

        private async Awaitable RunAsync(MatchStartInfo info)
        {
            try
            {
                var request = BuildIntro(info);

                // Visible from the very first frame, but nobody can fly or fire until GO.
                foreach (var ship in m_Ships)
                {
                    ship.ActivateControls(false);
                    ship.ActivateVisuals(true);
                }

                if (introSequence == null && !TryGetComponent(out introSequence))
                    introSequence = gameObject.AddComponent<MatchIntroSequence>();
                if (info.IntroJuice != null)
                    introSequence.Juice = info.IntroJuice;

                await introSequence.PlayAsync(request, StartPlay, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // The game scene unloaded mid-intro.
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                // Never strand players without controls because the intro failed.
                if (m_GameMode != null && !m_GameMode.IsMatchStarted)
                    StartPlay();
            }
        }

        private MatchIntroRequest BuildIntro(MatchStartInfo info)
        {
            m_Ships.Clear();
            var ships = new List<MatchIntroShip>();
            foreach (var player in info.Players)
            {
                if (info.ShipsByPlayer == null || !info.ShipsByPlayer.TryGetValue(player, out var shipObject) ||
                    shipObject == null)
                    continue;

                if (!shipObject.activeSelf)
                    shipObject.SetActive(true);

                var activation = shipObject.GetComponentInChildren<ShipActivation>(true);
                if (activation != null)
                    m_Ships.Add(activation);

                Splitscreen.SplitscreenCamera camera = null;
                info.CamerasByPlayer?.TryGetValue(player, out camera);
                ships.Add(new MatchIntroShip
                {
                    Info = new MatchIntroParticipant(shipObject.transform,
                        TextTables.Ui("Intro.PlayerTag", player.PlayerID), player.PilotName, player.PlayerColor),
                    VisualsRoot = activation != null ? activation.VisualsRoot : shipObject.transform,
                    Camera = camera,
                });
            }

            if (info.BotShips != null)
            {
                foreach (var botShip in info.BotShips)
                {
                    if (botShip == null)
                        continue;

                    if (!botShip.activeSelf)
                        botShip.SetActive(true);
                    var activation = botShip.GetComponentInChildren<ShipActivation>(true);
                    if (activation != null)
                        m_Ships.Add(activation);
                }
            }

            return new MatchIntroRequest
            {
                Ships = ships,
                Rule = m_GameMode.IntroRule,
                ModeName = info.Description?.Name,
                ModeAsset = info.Description as UnityEngine.Object,
                Objective = info.Description?.WinCondition,
                ThemeColor = info.Description?.ThemeColor ?? UI.Palette.Superficial35Palette.Cyan,
                ModeIcon = info.Description?.Icon,
                HudRoots = info.HudRoots,
                HoldBeforeReveal = () => info.LoadingScene.IsValid() && info.LoadingScene.isLoaded,
            };
        }

        // GO: the mode starts first, then pilots get their ships.
        private void StartPlay()
        {
            if (m_GameMode == null || m_GameMode.IsMatchStarted)
                return;

            m_GameMode.StartMatch();
            m_Match = MatchContext.Instance;
            if (m_Match != null)
            {
                m_DeathReporter = new ShipDeathReporter(m_Match);
                m_RespawnController = new ShipRespawnController(m_Match, m_GameMode.RespawnBehaviour, respawn);
                m_Match.ShipRespawned += SnapCamera;
            }
            foreach (var ship in m_Ships)
            {
                if (ship != null)
                    ship.ActivateControls(true);
            }
            MatchStarted?.Invoke();
        }

        private void Update()
        {
            if (!IsRunning)
                return;

            m_GameMode.TickGameMode();
            if (m_GameMode.ShouldEndMatch())
                EndMatch();
        }

        private void EndMatch()
        {
            if (m_Ended)
                return;

            m_Ended = true;
            StopDeathsAndRespawns();
            foreach (var ship in m_Ships)
            {
                if (ship != null)
                    ship.ActivateControls(false);
            }
            m_GameMode.EndGameMode();
            MatchEnded?.Invoke();
        }

        // A respawned ship has teleported; its player's camera cuts to it rather than sweeping across the arena.
        private void SnapCamera(int shipId)
        {
            if (m_Cameras == null)
                return;
            foreach (var pair in m_Cameras)
            {
                if (pair.Key != null && pair.Key.PlayerID == shipId && pair.Value != null)
                    pair.Value.SnapToTarget();
            }
        }

        private void StopDeathsAndRespawns()
        {
            m_DeathReporter?.Dispose();
            m_DeathReporter = null;
            m_RespawnController?.Dispose();
            m_RespawnController = null;
            if (m_Match != null)
                m_Match.ShipRespawned -= SnapCamera;
            m_Match = null;
        }

        protected override void OnSingletonDestroy()
        {
            StopDeathsAndRespawns();
            // Prepared modes hold rule bindings even before GO; release them whatever stage we reached.
            if (m_GameMode != null && !m_Ended)
                m_GameMode.EndGameMode();
            m_GameMode = null;
        }
    }
}
