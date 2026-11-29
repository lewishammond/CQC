using System;
using System.Collections.Generic;
using System.Globalization;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Loading;
using CQC.Game.Match;
using CQC.Game.MatchSpawning;
using CQC.Game.Simulation.Analysis;
using CQC.Game.Teams;
using Game.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Simulation
{
    /// <summary>
    /// Plays a <see cref="SimBatch"/> inside one Play Mode session (Editor or headless test run): for every variant and
    /// run it seeds randomness, seats bot-flown "camera slot" players plus bots, loads the match through the normal
    /// LoadingScene flow, records it with <see cref="SimRecorder"/>, and writes the results. Restores every setting it
    /// changes. Dev-only (CQC_SIM_HARNESS).
    /// </summary>
    [AutoStaticsCleanup]
    public sealed partial class SimDriver : MonoBehaviour
    {
        private const string LoadingSceneName = "LoadingScene";
        private const float FrameSeconds = 1f / 60f;
        private const float LoadTimeoutSeconds = 120f;

        private static SimDriver s_Current;

        private SimBatch m_Batch;
        private SimThresholdValues m_Limits;
        private readonly List<SimRun> m_Runs = new();
        private readonly List<SimRunMetrics> m_Metrics = new();
        private readonly Dictionary<string, SimPilot> m_PilotTemplates = new();
        private Func<string, SimPilot> m_DescribePilot;
        private readonly SimOverrides m_Overrides = new();

        private float m_TimeScale;
        private float m_CaptureDeltaTime;
        private float m_MaximumDeltaTime;
        private int m_TargetFrameRate;
        private int m_VSyncCount;

        /// <summary>The batch running now, or the last one (until another starts); null if none ran.</summary>
        public static SimDriver Current => s_Current;

        public SimBatch Batch => m_Batch;
        public bool IsDone { get; private set; }
        public string OutputFolder { get; private set; }
        /// <summary>Fatal error that stopped the batch; null when it finished.</summary>
        public string Error { get; private set; }
        public string Status { get; private set; } = "Starting";
        public int RunsDone => m_Runs.Count;
        public int RunsTotal => m_Batch != null ? m_Batch.VariantCount * m_Batch.RunsPerVariant : 0;
        public IReadOnlyList<SimRun> Runs => m_Runs;
        public IReadOnlyList<SimRunMetrics> Metrics => m_Metrics;
        public SimBatchSummary Summary { get; private set; }

        /// <summary>Starts <paramref name="batch"/>. Play Mode only; one batch at a time.</summary>
        public static SimDriver Run(SimBatch batch)
        {
            if (!Application.isPlaying)
                throw new InvalidOperationException("Simulation batches run in Play Mode.");
            if (s_Current != null && !s_Current.IsDone)
                throw new InvalidOperationException($"Batch '{s_Current.m_Batch.name}' is still running.");
            string problem = batch != null ? batch.Validate() : "No batch.";
            if (problem != null)
                throw new InvalidOperationException(problem);

            var go = new GameObject("SimDriver");
            DontDestroyOnLoad(go);
            var driver = go.AddComponent<SimDriver>();
            driver.m_Batch = batch;
            driver.m_Limits = batch.Thresholds != null ? batch.Thresholds.Values : new SimThresholdValues();
            driver.m_DescribePilot = name => driver.m_PilotTemplates.TryGetValue(name, out var p) ? Copy(p) : null;
            s_Current = driver;
            driver.RunBatchAsync();
            return driver;
        }

        private async void RunBatchAsync()
        {
            OutputFolder = SimOutput.CreateBatchFolder(m_Batch.name);
            ApplyTimeSettings();
            var overrides = m_Overrides;
            try
            {
                for (int v = 0; v < m_Batch.VariantCount; v++)
                {
                    overrides.Apply(m_Batch.OverridesFor(v));
                    try
                    {
                        for (int r = 0; r < m_Batch.RunsPerVariant; r++)
                            await PlayOneAsync(v, r);
                    }
                    finally
                    {
                        overrides.Restore();
                    }
                }

                Status = "Writing report";
                Summary = SimBatchAnalyzer.Summarize(m_Batch.name, m_Runs, m_Metrics,
                    DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                SimOutput.WriteBatch(OutputFolder, Summary, m_Runs, m_Metrics);
                Status = $"Done: {m_Runs.Count} runs → {OutputFolder}";
                Debug.Log($"[Sim] {Status}");
            }
            catch (Exception e)
            {
                Error = e.Message;
                Status = "Failed: " + e.Message;
                Debug.LogException(e);
            }
            finally
            {
                overrides.Restore();
                SimSpawnHooks.PlayerAutopilot = null;
                RestoreTimeSettings();
                IsDone = true;
            }
        }

        private async Awaitable PlayOneAsync(int variant, int repetition)
        {
            int seed = m_Batch.SeedFor(variant, repetition);
            var run = new SimRun();
            var info = run.Info;
            info.Batch = m_Batch.name;
            info.Variant = m_Batch.VariantName(variant);
            info.VariantIndex = variant;
            info.Repetition = repetition;
            info.Seed = seed;
            info.Map = m_Batch.MapFor(variant).name;
            info.Mode = m_Batch.ModeFor(variant).name;
            info.Speed = m_Batch.Speed;
            info.StartedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            Status = $"{info.Variant} run {repetition + 1}/{m_Batch.RunsPerVariant}: loading";
            double wallStart = Time.realtimeSinceStartupAsDouble;

            var previousRunner = MatchRunner.TryGetInstance(out var old) ? old : null;
            SimRecorder recorder = null;
            try
            {
                SetUpMatch(variant, repetition, seed);
                SceneManager.LoadScene(LoadingSceneName, LoadSceneMode.Single);

                MatchRunner runner = null;
                while (runner == null)
                {
                    await Awaitable.NextFrameAsync();
                    if (MatchRunner.TryGetInstance(out var found) && found != previousRunner)
                        runner = found;
                    var coordinator = FindAnyObjectByType<GameStartupCoordinator>();
                    if (coordinator != null && coordinator.HasLoadingFailed)
                        throw new InvalidOperationException("Loading failed: " + coordinator.LoadingStatus);
                    if (Time.realtimeSinceStartupAsDouble - wallStart > LoadTimeoutSeconds)
                        throw new TimeoutException($"The match didn't load within {LoadTimeoutSeconds:0}s.");
                }

                recorder = gameObject.AddComponent<SimRecorder>();
                recorder.Begin(run, runner, m_DescribePilot);
                while (!recorder.IsFinished)
                {
                    await Awaitable.NextFrameAsync();
                    DisableCamerasWithoutGraphics();
                    if (recorder.IsStarted)
                        Status = $"{info.Variant} run {repetition + 1}/{m_Batch.RunsPerVariant}: {recorder.MatchTime:0}s";
                    if (runner == null)
                        recorder.Stop(SimEndReason.Failed, "The match scene unloaded before the match ended.");
                    else if (Time.realtimeSinceStartupAsDouble - wallStart > m_Batch.WallTimeoutSeconds)
                        recorder.Stop(SimEndReason.Timeout);
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                Debug.LogWarning($"[Sim] {info.Variant} run {repetition + 1} failed: {e.Message}");
                if (recorder != null)
                    recorder.Stop(SimEndReason.Failed, e.Message);
                else
                {
                    info.EndReason = SimEndReason.Failed;
                    info.FailureMessage = e.Message;
                }
            }
            finally
            {
                if (recorder != null)
                    Destroy(recorder);
            }

            info.WallSeconds = (float)(Time.realtimeSinceStartupAsDouble - wallStart);
            var metrics = SimRunAnalyzer.Analyze(run, m_Limits);
            m_Runs.Add(run);
            m_Metrics.Add(metrics);
            SimOutput.WriteRun(OutputFolder, run, metrics);
            Debug.Log($"[Sim] {info.Variant} run {repetition + 1}: {info.EndReason}, {info.Duration:0}s, winner '{run.Winner}', {metrics.Flags.Count} flag(s).");
        }

        /// <summary>Seats the players and bots for one run and fills in <see cref="GameStartupInfo"/>.</summary>
        private void SetUpMatch(int variant, int repetition, int seed)
        {
            UnityEngine.Random.InitState(seed);
            var random = new System.Random(seed);
            var mode = m_Batch.ModeFor(variant);
            m_PilotTemplates.Clear();

            GameStartupInfo.ClearPlaylist();
            GameStartupInfo.SetGameMode(mode);
            GameStartupInfo.SetMap(m_Batch.MapFor(variant));

            var rules = GameStartupInfo.RuleOverrides;
            rules.Clear();
            if (m_Batch.MatchSeconds > 0f)
                rules.Set(TimeLimitRule.SettingId, m_Batch.MatchSeconds);
            if (m_Batch.ScoreLimit > 0f)
            {
                rules.Set(KillLimitRule.SettingId, m_Batch.ScoreLimit);
                rules.Set(CaptureLimitRule.SettingId, m_Batch.ScoreLimit);
                rules.Set(HoldLimitRule.SettingId, m_Batch.ScoreLimit); // King of the Hill: seconds held
            }

            int cameras = Mathf.Clamp(m_Batch.CameraSlots, 1, m_Batch.Pilots);
            var players = IPlayerDatabase.Get();
            if (players.IsLocked)
                players.Unlock();
            players.ResetPlayers();
            var difficultyByPlayer = new Dictionary<IPlayer, int>();
            for (int slot = 0; slot < cameras; slot++)
            {
                var ship = m_Batch.ShipFor(slot, repetition, random);
                var player = new Player(slot + 1, default) { PilotName = $"Cam{slot + 1}" };
                var team = m_Batch.TeamFor(slot);
                if (team != TeamId.None)
                    player.Team = team;
                player.SelectedShip = ship;
                players.AddPlayer(player);
                GameStartupInfo.SetShipForPlayer(player, ship);
                difficultyByPlayer[player] = (int)m_Batch.DifficultyFor(slot);
                m_PilotTemplates[player.PilotName] = Template(slot, true, m_Batch.DifficultyFor(slot), ship);
            }

            var bots = GameStartupInfo.Bots;
            bots.SetCount(0);
            int next = 1;
            bots.SetCount(m_Batch.Pilots - cameras, null, () => $"Bot{next++}");
            for (int i = 0; i < bots.Count; i++)
            {
                int slot = cameras + i;
                var ship = m_Batch.ShipFor(slot, repetition, random);
                bots.SetDifficulty(i, m_Batch.DifficultyFor(slot));
                bots.SetTeam(i, m_Batch.TeamFor(slot));
                bots.SetShip(i, ship);
                m_PilotTemplates[bots.Bots[i].Name] = Template(slot, false, m_Batch.DifficultyFor(slot), ship);
            }

            var brainLayer = mode.BotBrainLayerAsset;
            SimSpawnHooks.PlayerAutopilot = player =>
                difficultyByPlayer.TryGetValue(player, out int level)
                    ? new BotRequest(player.PilotName, level, TeamId.None, brainLayer)
                    : null;
        }

        private static SimPilot Template(int slot, bool camera, BotDifficulty difficulty, ShipDefinition.ShipDefinition ship) =>
            new() { Slot = slot, CameraSlot = camera, Difficulty = (int)difficulty, Ship = ship != null ? ship.name : string.Empty };

        private static SimPilot Copy(SimPilot p) =>
            new() { Slot = p.Slot, CameraSlot = p.CameraSlot, Difficulty = p.Difficulty, Ship = p.Ship, Team = p.Team };

        // Every frame advances exactly Speed/60 game seconds, however long it really takes: runs are faster than real
        // time and don't depend on the machine's frame rate.
        private void ApplyTimeSettings()
        {
            m_TimeScale = Time.timeScale;
            m_CaptureDeltaTime = Time.captureDeltaTime;
            m_MaximumDeltaTime = Time.maximumDeltaTime;
            m_TargetFrameRate = Application.targetFrameRate;
            m_VSyncCount = QualitySettings.vSyncCount;

            Time.captureDeltaTime = FrameSeconds;
            Time.timeScale = m_Batch.Speed;
            Time.maximumDeltaTime = Mathf.Max(m_MaximumDeltaTime, FrameSeconds * m_Batch.Speed + 0.01f);
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
        }

        private Camera[] m_CameraBuffer = new Camera[16];

        /// <summary>
        /// Under -nographics there is no GPU, yet URP still renders every camera each frame and logs thousands of
        /// errors per match. Cameras only show the match, so switching them off changes nothing the recorder measures.
        /// </summary>
        private void DisableCamerasWithoutGraphics()
        {
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                return;
            if (Camera.allCamerasCount > m_CameraBuffer.Length)
                m_CameraBuffer = new Camera[Camera.allCamerasCount * 2];
            int count = Camera.GetAllCameras(m_CameraBuffer);
            for (int i = 0; i < count; i++)
            {
                m_CameraBuffer[i].enabled = false;
                m_CameraBuffer[i] = null;
            }
        }

        private void RestoreTimeSettings()
        {
            Time.timeScale = m_TimeScale;
            Time.captureDeltaTime = m_CaptureDeltaTime;
            Time.maximumDeltaTime = m_MaximumDeltaTime;
            Application.targetFrameRate = m_TargetFrameRate;
            QualitySettings.vSyncCount = m_VSyncCount;
        }

        private void OnDestroy()
        {
            if (IsDone)
                return;
            // Play Mode ended mid-batch: still put everything back.
            m_Overrides.Restore();
            SimSpawnHooks.PlayerAutopilot = null;
            RestoreTimeSettings();
        }
    }
}
