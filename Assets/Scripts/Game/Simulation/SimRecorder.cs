using System;
using System.Collections.Generic;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Arena;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Match;
using CQC.Game.PowerUps;
using CQC.Game.Props.CTF;
using CQC.Game.Props.Hill;
using CQC.Game.Ship;
using CQC.Game.Simulation.Analysis;
using CQC.Game.Weapons;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Simulation
{
    /// <summary>
    /// Records one match for the simulation harness by listening to the game's existing events (kills, damage, shots,
    /// flags, power-ups, AI decisions, scores, console errors) and sampling every ship a few times a second. It only
    /// observes; it never changes gameplay. Dev-only (CQC_SIM_HARNESS).
    /// </summary>
    public sealed class SimRecorder : MonoBehaviour
    {
        private const float SampleInterval = 0.25f;

        private sealed class Tracked
        {
            public int Id;
            public ShipMovement Movement;
            public ShipHealth Health;
            public ShipLifecycle Lifecycle;
            public readonly List<(Weapon weapon, Action handler)> Weapons = new();
            public ShipPowerUps PowerUps;
            public Action<PowerUpEffect> PowerUpHandler;
            public Action<ShipDamage> DamageHandler;
            public Action<ShipDamage> ShieldHandler;
            public UtilityAgent Agent;
            public Action<IUtilityBrain, BrainDecision> DecisionHandler;
            public readonly Dictionary<UtilityBrainId, UtilityActionId> LastActions = new();
        }

        private readonly List<Tracked> m_Ships = new();
        private readonly Dictionary<int, Tracked> m_ById = new();
        private readonly List<(FlagState flag, Action<FlagPhase> phase, Action<FlagState, ShipMovement> captured)> m_Flags = new();
        private readonly HashSet<FlagState> m_TrackedFlags = new();
        private readonly List<float> m_FrameMs = new(1 << 16);

        private SimRun m_Run;
        private Func<string, SimPilot> m_DescribePilot;
        private MatchRunner m_Runner;
        private MatchContext m_Match;
        private IScoreboard m_Scoreboard;
        private float m_StartTime;
        private float m_NextSample;
        private bool m_Started;

        /// <summary>The run being filled in; complete once <see cref="IsFinished"/>.</summary>
        public SimRun Run => m_Run;
        public bool IsStarted => m_Started;
        public bool IsFinished { get; private set; }
        /// <summary>Game seconds since GO.</summary>
        public float MatchTime => m_Started ? Time.time - m_StartTime : 0f;

        /// <param name="describePilot">Fills in slot, difficulty, ship and camera slot for a pilot name (the
        /// driver knows what it asked for); may return null for an unknown pilot.</param>
        public void Begin(SimRun run, MatchRunner runner, Func<string, SimPilot> describePilot)
        {
            m_Run = run;
            m_DescribePilot = describePilot;
            m_Runner = runner;
            runner.MatchStarted += OnMatchStarted;
            runner.MatchEnded += OnMatchEnded;
            Application.logMessageReceived += OnLog;
            if (runner.IsRunning)
                OnMatchStarted();
        }

        /// <summary>Stops recording without a natural end (timeout or failure).</summary>
        public void Stop(string endReason, string failure = null)
        {
            if (IsFinished)
                return;
            m_Run.Info.FailureMessage = failure;
            Finish(endReason);
        }

        private void OnMatchStarted()
        {
            if (m_Started)
                return;
            m_Started = true;
            m_StartTime = Time.time;
            m_NextSample = 0f;
            m_Scoreboard = m_Runner.GameMode?.Scoreboard;
            MatchContext.TryGetInstance(out m_Match);

            var arena = FindAnyObjectByType<ArenaBounds>();
            if (arena != null)
            {
                m_Run.ArenaX = arena.Center.x;
                m_Run.ArenaY = arena.Center.y;
                m_Run.ArenaRadius = arena.Radius;
            }

            ReadRules();
            foreach (var movement in ShipRegistry.All)
                Track(movement);
            ShipRegistry.Registered += Track;

            // Flags appear after the mode's first-spawn delay (and again after captures), so bases are polled in Sample.
            bool flagMode = m_Runner.GameMode != null && m_Runner.GameMode.TryGetRule(out FlagSpawnTimingRule _);
            bool hillMode = m_Runner.GameMode != null && m_Runner.GameMode.TryGetRule(out HillSelectionRule _);
            m_Run.Info.Objective = flagMode || FlagBase.All.Count > 0 ? "Flags" : hillMode || HillZone.All.Count > 0 ? "Hill" : string.Empty;
            TrackNewFlags();

            if (m_Match != null)
            {
                m_Match.ShipKilled += OnKilled;
                m_Match.ShipRespawned += OnRespawned;
                m_Match.ShipOutOfBoundsChanged += OnOutOfBounds;
                m_Match.HillStatusChanged += OnHillStatus;
            }
            ProjectileEvents.Hit += OnProjectileHit;
            if (m_Scoreboard != null)
                m_Scoreboard.ValueChanged += OnScore;

            Add(SimEvent.Of(0f, SimEventType.MatchStarted));
            Sample();
        }

        private void ReadRules()
        {
            var mode = m_Runner.GameMode;
            if (mode == null)
                return;
            m_Run.Info.TeamBased = mode.UsesTeams;
            if (mode.TryGetRule(out KillLimitRule kills) && !kills.IsUnlimited)
                m_Run.Info.ScoreLimit = kills.KillLimit;
            else if (mode.TryGetRule(out CaptureLimitRule captures) && !captures.IsUnlimited)
                m_Run.Info.ScoreLimit = captures.CaptureLimit;
            else if (mode.TryGetRule(out HoldLimitRule hold) && !hold.IsUnlimited)
                m_Run.Info.ScoreLimit = hold.HoldSeconds;
            if (mode.TryGetRule(out IMatchClock clock) && !clock.IsUnlimited)
                m_Run.Info.TimeLimitSeconds = clock.DurationSeconds;
        }

        private void OnMatchEnded()
        {
            // The clock stops (and reads its full duration again) once the match ends, so compare our own timer.
            bool timeUp = m_Run.Info.TimeLimitSeconds > 0f && MatchTime >= m_Run.Info.TimeLimitSeconds - 0.5f;
            Finish(timeUp ? SimEndReason.TimeLimit : SimEndReason.ScoreLimit);
        }

        private void Finish(string endReason)
        {
            if (IsFinished)
                return;
            IsFinished = true;
            if (m_Started)
                Sample();
            m_Run.Info.EndReason = endReason;
            m_Run.Info.Duration = MatchTime;
            Add(SimEvent.Of(MatchTime, SimEventType.MatchEnded));
            ReadFinalScores();
            ReadFrameTimes();
            Unsubscribe();
        }

        private void ReadFinalScores()
        {
            if (m_Scoreboard == null)
                return;
            var scores = new Dictionary<IScoreable, float>();
            m_Scoreboard.ReadScores(scores);
            float best = float.MinValue;
            bool tie = false;
            foreach (var pair in scores)
            {
                var entry = new SimScore { Name = pair.Key.DisplayName, Score = pair.Value, Team = TeamNumber(pair.Key) };
                m_Run.FinalScores.Add(entry);
                if (pair.Value > best)
                {
                    best = pair.Value;
                    m_Run.Winner = entry.Name;
                    tie = false;
                }
                else if (Mathf.Approximately(pair.Value, best))
                    tie = true;
            }
            if (tie || best <= 0f)
                m_Run.Winner = string.Empty;
        }

        private int TeamNumber(IScoreable scorer)
        {
            if (m_Match == null)
                return 0;
            var teams = m_Match.Teams;
            for (int i = 0; i < teams.Count; i++)
            {
                if (ReferenceEquals(teams[i], scorer))
                    return i + 1;
            }
            foreach (var pilot in m_Run.Pilots)
            {
                if (pilot.Name == scorer.DisplayName)
                    return pilot.Team;
            }
            return 0;
        }

        private void ReadFrameTimes()
        {
            if (m_FrameMs.Count == 0)
                return;
            m_FrameMs.Sort();
            m_Run.FrameMsMax = m_FrameMs[^1];
            m_Run.FrameMsP99 = m_FrameMs[Mathf.Clamp((int)(m_FrameMs.Count * 0.99f), 0, m_FrameMs.Count - 1)];
        }

        private void Update()
        {
            if (!m_Started || IsFinished)
                return;
            m_FrameMs.Add(Time.unscaledDeltaTime * 1000f);
            if (MatchTime >= m_NextSample)
                Sample();
        }

        private void Sample()
        {
            m_NextSample = MatchTime + SampleInterval;
            TrackNewFlags();
            m_Run.Info.FlagBases = Math.Max(m_Run.Info.FlagBases, FlagBase.All.Count);
            m_Run.Info.HillZones = Math.Max(m_Run.Info.HillZones, HillZone.All.Count);
            float t = MatchTime;
            foreach (var ship in m_Ships)
            {
                if (ship.Movement == null)
                    continue;
                Vector2 position = ship.Movement.Position;
                Vector2 velocity = ship.Movement.Velocity;
                m_Run.Samples.Add(new SimSample
                {
                    T = t, Pilot = ship.Id, X = position.x, Y = position.y, Vx = velocity.x, Vy = velocity.y,
                    Heading = ship.Movement.HeadingDegrees,
                    Health01 = ship.Health != null ? ship.Health.Normalized : 1f,
                    Alive = ship.Lifecycle == null || ship.Lifecycle.IsAlive
                });
            }
        }

        // ---- Ships ----

        private void Track(ShipMovement movement)
        {
            if (movement == null)
                return;
            int id = ShipOwner.IdOf(movement.gameObject);
            if (id == ShipOwner.NoOwner || m_ById.ContainsKey(id))
                return;

            var root = movement.transform.root.gameObject;
            var ship = new Tracked
            {
                Id = id,
                Movement = movement,
                Health = root.GetComponentInChildren<ShipHealth>(true),
                Lifecycle = root.GetComponentInChildren<ShipLifecycle>(true),
                PowerUps = root.GetComponentInChildren<ShipPowerUps>(true),
                Agent = root.GetComponentInChildren<UtilityAgent>(true)
            };
            m_Ships.Add(ship);
            m_ById[id] = ship;
            AddPilot(id);

            if (ship.Health != null)
            {
                ship.DamageHandler = d => OnDamage(ship, d, SimEventType.Damage);
                ship.ShieldHandler = d => OnDamage(ship, d, SimEventType.ShieldDamage);
                ship.Health.Damaged += ship.DamageHandler;
                ship.Health.ShieldDamaged += ship.ShieldHandler;
            }
            foreach (var weapon in root.GetComponentsInChildren<Weapon>(true))
            {
                Action handler = () => Add(At(ship, SimEvent.Of(MatchTime, SimEventType.Shot, ship.Id)));
                weapon.Fired += handler;
                ship.Weapons.Add((weapon, handler));
            }
            if (ship.PowerUps != null)
            {
                ship.PowerUpHandler = effect =>
                {
                    var e = At(ship, SimEvent.Of(MatchTime, SimEventType.PowerUp, ship.Id));
                    e.Text = effect != null ? effect.name : string.Empty;
                    Add(e);
                };
                ship.PowerUps.EffectStarted += ship.PowerUpHandler;
            }
            if (ship.Agent != null)
            {
                ship.DecisionHandler = (brain, decision) => OnDecision(ship, brain, decision);
                ship.Agent.DecisionChanged += ship.DecisionHandler;
            }
        }

        private void AddPilot(int id)
        {
            string name = m_Match != null && m_Match.TryGetScoreable(id, out var scoreable) ? scoreable.DisplayName
                : IPlayerDatabase.Get().TryGetPlayer(id, out var player) ? player.PilotName
                : $"Ship {id}";
            var pilot = m_DescribePilot?.Invoke(name) ?? new SimPilot { Slot = m_Run.Pilots.Count };
            pilot.Id = id;
            pilot.Name = name;
            if (m_Match != null && m_Match.TryGetTeam(id, out var team))
                pilot.Team = TeamNumber(team);
            m_Run.Pilots.Add(pilot);
        }

        private void OnDamage(Tracked victim, ShipDamage damage, SimEventType type)
        {
            int instigator = damage.Instigator != null ? ShipOwner.IdOf(damage.Instigator) : -1;
            if (instigator == ShipOwner.NoOwner)
                instigator = -1;
            var e = At(victim, SimEvent.Of(MatchTime, type, victim.Id, instigator));
            e.Value = damage.Amount;
            e.Text = damage.Source.ToString();
            if (instigator >= 0 && instigator != victim.Id && m_ById.TryGetValue(instigator, out var attacker) &&
                attacker.Movement != null && victim.Movement != null)
                e.Distance = Vector2.Distance(attacker.Movement.Position, victim.Movement.Position);
            Add(e);
        }

        private void OnDecision(Tracked ship, IUtilityBrain brain, BrainDecision decision)
        {
            if (brain == null || brain.Id == null)
                return;
            // DecisionChanged also fires for target switches; only record a change of action.
            if (ship.LastActions.TryGetValue(brain.Id, out var last) && last == decision.Action)
                return;
            ship.LastActions[brain.Id] = decision.Action;
            var e = At(ship, SimEvent.Of(MatchTime, SimEventType.ActionChanged, ship.Id));
            e.Text = brain.Id.name + ":" + (decision.Action != null ? decision.Action.name : "None");
            Add(e);
        }

        private void OnKilled(PlayerKilledEvent killed)
        {
            m_ById.TryGetValue(killed.VictimId, out var victim);
            int killer = killed.IsSuicide ? -1 : killed.KillerId;
            Add(At(victim, SimEvent.Of(MatchTime, SimEventType.Kill, killed.VictimId, killer)));
            if (victim != null)
                victim.LastActions.Clear();
        }

        private void OnRespawned(int shipId)
        {
            m_ById.TryGetValue(shipId, out var ship);
            Add(At(ship, SimEvent.Of(MatchTime, SimEventType.Respawn, shipId)));
        }

        private void OnOutOfBounds(ShipOutOfBoundsEvent change)
        {
            m_ById.TryGetValue(change.ShipId, out var ship);
            var type = change.IsOutside ? SimEventType.OutOfBounds : SimEventType.BackInBounds;
            Add(At(ship, SimEvent.Of(MatchTime, type, change.ShipId)));
        }

        private void OnProjectileHit(ProjectileHit hit)
        {
            int shooter = hit.Instigator != null ? ShipOwner.IdOf(hit.Instigator) : ShipOwner.NoOwner;
            if (shooter == ShipOwner.NoOwner)
                return;
            int struck = hit.Struck != null ? ShipOwner.IdOf(hit.Struck) : ShipOwner.NoOwner;
            var e = SimEvent.Of(MatchTime, SimEventType.Hit, shooter, struck == ShipOwner.NoOwner ? -1 : struck);
            e.X = hit.Point.x;
            e.Y = hit.Point.y;
            e.Value = hit.Damage;
            Add(e);
        }

        private void OnScore(IScoreable scorer, float total)
        {
            var e = SimEvent.Of(MatchTime, SimEventType.Score);
            e.Text = scorer.DisplayName;
            e.Value = total;
            Add(e);
        }

        // ---- Flags ----

        private void TrackNewFlags()
        {
            foreach (var flagBase in FlagBase.All)
            {
                var flag = flagBase != null ? flagBase.Flag : null;
                if (flag != null && m_TrackedFlags.Add(flag))
                    TrackFlag(flag);
            }
        }

        private void TrackFlag(FlagState flag)
        {
            Action<FlagPhase> phase = p => OnFlagPhase(flag, p);
            Action<FlagState, ShipMovement> captured = (f, carrier) =>
            {
                int id = carrier != null ? ShipOwner.IdOf(carrier.gameObject) : -1;
                var e = SimEvent.Of(MatchTime, SimEventType.FlagCaptured, id);
                e.Value = (int)f.DefendingTeam;
                SetPosition(ref e, f.transform.position);
                Add(e);
            };
            flag.PhaseChanged += phase;
            flag.Captured += captured;
            m_Flags.Add((flag, phase, captured));
        }

        private void OnFlagPhase(FlagState flag, FlagPhase phase)
        {
            SimEventType type;
            switch (phase)
            {
                case FlagPhase.Carried: type = SimEventType.FlagPickedUp; break;
                case FlagPhase.Dropped: type = SimEventType.FlagDropped; break;
                case FlagPhase.AtBase: type = SimEventType.FlagReturned; break;
                default: return;
            }
            int carrier = flag.Carrier != null ? ShipOwner.IdOf(flag.Carrier.gameObject) : -1;
            var e = SimEvent.Of(MatchTime, type, carrier);
            e.Value = (int)flag.DefendingTeam;
            SetPosition(ref e, flag.transform.position);
            Add(e);
        }

        // ---- Hills ----

        private void OnHillStatus(HillStatusEvent status)
        {
            SimEventType type;
            switch (status.Status)
            {
                case HillStatus.Captured: type = SimEventType.HillCaptured; break;
                case HillStatus.Contested: type = SimEventType.HillContested; break;
                case HillStatus.Moving: type = SimEventType.HillMoved; break;
                case HillStatus.Neutral: type = SimEventType.HillNeutral; break;
                case HillStatus.Live: type = SimEventType.HillLive; break;
                default: return;
            }
            int holder = status.Status == HillStatus.Captured ? status.HolderShipId : -1;
            var e = SimEvent.Of(MatchTime, type, holder, status.PreviousHolderShipId >= 0 ? status.PreviousHolderShipId : -1);
            e.Value = status.HillIndex;
            var hill = HillZone.Find(status.HillIndex);
            if (hill != null)
                SetPosition(ref e, hill.Position);
            Add(e);
        }

        // ---- Console ----

        private void OnLog(string message, string stackTrace, LogType type)
        {
            if (IsFinished || message.StartsWith("[Sim]", StringComparison.Ordinal))
                return;
            bool warning = type == LogType.Warning;
            if (!warning && type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;
            var e = SimEvent.Of(MatchTime, warning ? SimEventType.LogWarning : SimEventType.LogError);
            e.Text = type == LogType.Exception && !string.IsNullOrEmpty(stackTrace)
                ? message + "\n" + FirstLines(stackTrace, 4) : message;
            Add(e);
        }

        private static string FirstLines(string text, int lines)
        {
            int index = 0;
            for (int i = 0; i < lines && index >= 0; i++)
                index = text.IndexOf('\n', index + 1);
            return index < 0 ? text : text.Substring(0, index);
        }

        // ---- Helpers ----

        private void Add(SimEvent e)
        {
            if (!IsFinished || e.Type == SimEventType.MatchEnded)
                m_Run.Events.Add(e);
        }

        private static SimEvent At(Tracked ship, SimEvent e)
        {
            if (ship?.Movement != null)
                SetPosition(ref e, ship.Movement.Position);
            return e;
        }

        private static void SetPosition(ref SimEvent e, Vector2 position)
        {
            e.X = position.x;
            e.Y = position.y;
        }

        private void Unsubscribe()
        {
            if (m_Runner != null)
            {
                m_Runner.MatchStarted -= OnMatchStarted;
                m_Runner.MatchEnded -= OnMatchEnded;
            }
            Application.logMessageReceived -= OnLog;
            ShipRegistry.Registered -= Track;
            ProjectileEvents.Hit -= OnProjectileHit;
            if (m_Scoreboard != null)
                m_Scoreboard.ValueChanged -= OnScore;
            if (m_Match != null)
            {
                m_Match.ShipKilled -= OnKilled;
                m_Match.ShipRespawned -= OnRespawned;
                m_Match.ShipOutOfBoundsChanged -= OnOutOfBounds;
                m_Match.HillStatusChanged -= OnHillStatus;
            }
            foreach (var ship in m_Ships)
            {
                if (ship.Health != null)
                {
                    ship.Health.Damaged -= ship.DamageHandler;
                    ship.Health.ShieldDamaged -= ship.ShieldHandler;
                }
                foreach (var (weapon, handler) in ship.Weapons)
                {
                    if (weapon != null)
                        weapon.Fired -= handler;
                }
                if (ship.PowerUps != null)
                    ship.PowerUps.EffectStarted -= ship.PowerUpHandler;
                if (ship.Agent != null)
                    ship.Agent.DecisionChanged -= ship.DecisionHandler;
            }
            foreach (var (flag, phase, captured) in m_Flags)
            {
                if (flag == null)
                    continue;
                flag.PhaseChanged -= phase;
                flag.Captured -= captured;
            }
        }

        private void OnDestroy()
        {
            if (!IsFinished && m_Run != null)
                Stop(SimEndReason.Failed, "The recorder was destroyed before the match ended (scene unloaded?).");
        }
    }
}
