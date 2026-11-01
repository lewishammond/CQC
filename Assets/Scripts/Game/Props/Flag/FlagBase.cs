using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Props.CTF.Presentation;
using CQC.Game.Ship;
using CQC.Game.Teams;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.Props.CTF
{
    /// <summary>
    /// A team's flag base in Capture the Flag. It spawns the team's flag, and scores when one of its own ships carries
    /// the enemy flag inside its capture radius while its own flag is home. A carrier waiting inside while its own flag
    /// is away scores the moment that flag comes home.
    /// <para>
    /// It also times its flag: the first spawn after the match starts, and the respawn after the flag is captured. A
    /// game mode sets both with <see cref="Configure"/> and starts the first countdown with
    /// <see cref="BeginInitialSpawn"/>. Without a mode (debug scenes) the base uses its own serialized timings and
    /// starts counting as soon as it starts.
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    [AutoStaticsCleanup]
    public sealed partial class FlagBase : MonoBehaviour
    {
        private static readonly List<FlagBase> s_All = new();
        private static bool s_Configured;
        private static bool s_InitialSpawnBegun;
        private static float s_FirstSpawnDelay;
        private static float s_RespawnCooldown;

        [SerializeField, Tooltip("The team this base belongs to. Its flag is defended by this team.")]
        private TeamId team = TeamId.A;
        [SerializeField, Min(0.1f), Tooltip("A carrier of this team inside this radius scores, in world units.")]
        private float captureRadius = 6f;
        [SerializeField, Tooltip("The flag this base spawns.")]
        private FlagState flagPrefab;
        [SerializeField, Tooltip("The look of the base pad. Optional.")]
        private FlagBaseView view;

        [Header("Without a game mode")]
        [SerializeField, Min(0f), Tooltip("Debug scenes only: seconds from Start to the first flag spawn. A game mode " +
                                          "sets this from its match settings instead.")]
        private float defaultFirstSpawnDelay;
        [SerializeField, Min(0f), Tooltip("Debug scenes only: seconds a captured flag stays hidden before it respawns. " +
                                          "A game mode sets this from its match settings instead.")]
        private float defaultRespawnCooldown = 5f;

        private FlagState m_Flag;
        private bool m_AwaitingFirstSpawn;
        private bool m_CountdownRunning;
        private float m_CountdownElapsed;
        private float m_CountdownDuration;

        /// <summary>Every enabled flag base.</summary>
        public static IReadOnlyList<FlagBase> All => s_All;

        /// <summary>Whether a game mode has set the timings (<see cref="Configure"/>).</summary>
        public static bool IsConfigured => s_Configured;

        public TeamId Team => team;
        public float CaptureRadius => captureRadius;
        public Vector2 Position => transform.position;

        /// <summary>This base's own flag, once spawned (from Start on).</summary>
        public FlagState Flag => m_Flag;

        /// <summary>Seconds from match start to the first flag spawn, from the mode or the serialized default.</summary>
        public float FirstSpawnDelay => s_Configured ? s_FirstSpawnDelay : defaultFirstSpawnDelay;

        /// <summary>Seconds a captured flag stays hidden before it respawns, from the mode or the serialized default.</summary>
        public float RespawnCooldown => s_Configured ? s_RespawnCooldown : defaultRespawnCooldown;

        /// <summary>True while the respawn or first-spawn countdown runs.</summary>
        public bool IsCountingDown => m_CountdownRunning;

        /// <summary>
        /// Sets both flag timings for every base, now and spawned later, and makes bases wait for
        /// <see cref="BeginInitialSpawn"/> before their first countdown. Game modes call this when they bind.
        /// </summary>
        public static void Configure(float firstSpawnDelay, float respawnCooldown) {
            s_Configured = true;
            s_InitialSpawnBegun = false;
            s_FirstSpawnDelay = Mathf.Max(0f, firstSpawnDelay);
            s_RespawnCooldown = Mathf.Max(0f, respawnCooldown);
            foreach (FlagBase flagBase in s_All)
                flagBase.WaitForInitialSpawn();
        }

        /// <summary>Starts the first-spawn countdown on every base (and on bases spawned later). Call when play begins.</summary>
        public static void BeginInitialSpawn() {
            s_InitialSpawnBegun = true;
            foreach (FlagBase flagBase in s_All)
                flagBase.StartInitialCountdown();
        }

        /// <summary>Forgets the mode's timings, so bases fall back to their serialized ones. Game modes call this when they unbind.</summary>
        public static void ClearConfiguration() {
            s_Configured = false;
            s_InitialSpawnBegun = false;
        }

        /// <summary>The base of <paramref name="baseTeam"/>, or null.</summary>
        public static FlagBase Of(TeamId baseTeam) {
            foreach (FlagBase flagBase in s_All) {
                if (flagBase.team == baseTeam)
                    return flagBase;
            }
            return null;
        }

        /// <summary>Sets the team and capture radius. Call straight after instantiating, before Start.</summary>
        public void Setup(TeamId baseTeam, float radius) {
            team = baseTeam;
            captureRadius = Mathf.Max(0.1f, radius);
        }

        private void Reset() {
            view = GetComponentInChildren<FlagBaseView>();
        }

        private void OnEnable() {
            if (!s_All.Contains(this))
                s_All.Add(this);
        }

        private void OnDisable() {
            s_All.Remove(this);
        }

        private void Start() {
            if (view != null) {
                view.SetTeamColour(FlagState.SwatchOf(team));
                view.SetRadius(captureRadius);
            }

            SpawnFlag();
            m_AwaitingFirstSpawn = true;
            if (!s_Configured || s_InitialSpawnBegun)
                StartInitialCountdown();
            else
                WaitForInitialSpawn();
        }

        private void OnDestroy() {
            if (m_Flag != null) {
                m_Flag.PhaseChanged -= OnOwnFlagPhaseChanged;
                m_Flag.Captured -= OnOwnFlagCaptured;
                Destroy(m_Flag.gameObject);
            }
        }

        private void SpawnFlag() {
            if (flagPrefab == null) {
                Debug.LogError($"{name}: no flag prefab to spawn.", this);
                return;
            }

            m_Flag = Instantiate(flagPrefab, transform.position, Quaternion.identity);
            m_Flag.name = $"Flag {team}";
            SceneManager.MoveGameObjectToScene(m_Flag.gameObject, gameObject.scene);
            m_Flag.Initialise(transform.position, team, startHidden: true);
            m_Flag.PhaseChanged += OnOwnFlagPhaseChanged;
            m_Flag.Captured += OnOwnFlagCaptured;
            if (view != null)
                view.SetFlagAway(true);
        }

        private void WaitForInitialSpawn() {
            if (!m_AwaitingFirstSpawn)
                return;
            // Hold the countdown at its start until play begins.
            m_CountdownRunning = false;
            if (view != null)
                view.SetCountdown(0f);
        }

        private void StartInitialCountdown() {
            if (m_AwaitingFirstSpawn)
                StartCountdown(FirstSpawnDelay);
        }

        private void StartCountdown(float seconds) {
            m_CountdownElapsed = 0f;
            m_CountdownDuration = seconds;
            m_CountdownRunning = true;
            if (view != null)
                view.SetCountdown(0f);
        }

        private void Update() {
            if (!m_CountdownRunning)
                return;

            m_CountdownElapsed += Time.deltaTime;
            if (m_CountdownElapsed < m_CountdownDuration) {
                if (view != null)
                    view.SetCountdown(m_CountdownElapsed / m_CountdownDuration);
                return;
            }

            m_CountdownRunning = false;
            m_AwaitingFirstSpawn = false;
            if (view != null)
                view.SetCountdown(-1f);
            if (m_Flag != null)
                m_Flag.Respawn();
        }

        private void FixedUpdate() => TryCapture();

        /// <summary>
        /// Scores if a ship of this team carries the enemy flag inside the capture radius while this base's own flag is
        /// home. Runs every physics step, and again when the own flag comes home.
        /// </summary>
        private void TryCapture() {
            if (team == TeamId.None || m_Flag == null || !m_Flag.IsHome)
                return;

            foreach (FlagBase other in s_All) {
                FlagState enemyFlag = other.m_Flag;
                if (other == this || enemyFlag == null || enemyFlag.Phase != FlagPhase.Carried)
                    continue;
                if (enemyFlag.DefendingTeam == team || enemyFlag.DefendingTeam == TeamId.None)
                    continue;

                ShipMovement carrier = enemyFlag.Carrier;
                if (carrier == null || ShipTeam.Of(carrier.gameObject) != team || !Contains(carrier.Position))
                    continue;

                Capture(enemyFlag, carrier);
                return;
            }
        }

        private void Capture(FlagState enemyFlag, ShipMovement carrier) {
            TeamId flagTeam = enemyFlag.DefendingTeam;
            enemyFlag.Capture(carrier, Position);
            // After merging teams: if (view != null) view.PlayScored(FlagState.SwatchOf(team));
            if (MatchContext.HasInstance)
                MatchContext.Instance.RaiseFlagCaptured(new FlagCapturedEvent(ShipOwner.IdOf(carrier.gameObject), team, flagTeam));
        }

        /// <summary>Whether <paramref name="point"/> is inside the capture radius.</summary>
        public bool Contains(Vector2 point) => (point - Position).sqrMagnitude <= captureRadius * captureRadius;

        private void OnOwnFlagPhaseChanged(FlagPhase phase) {
            if (view != null)
                view.SetFlagAway(phase != FlagPhase.AtBase);
            // A carrier waiting in the base scores the moment its own flag is home again.
            if (phase == FlagPhase.AtBase)
                TryCapture();
        }

        private void OnOwnFlagCaptured(FlagState flag, ShipMovement by) {
            m_AwaitingFirstSpawn = false;
            StartCountdown(RespawnCooldown);
        }

        private void OnDrawGizmosSelected() {
            Gizmos.color = team == TeamId.B ? Superficial35Palette.Red : Superficial35Palette.Blue;
            const int segments = 48;
            Vector3 previous = transform.position + Vector3.right * captureRadius;
            for (int i = 1; i <= segments; i++) {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 next = transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * captureRadius;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
    }
}
