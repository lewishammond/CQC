using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.MatchResults;
using UnityEngine;

namespace CQC.Game.MatchEnd
{
    /// <summary>
    /// Records the per-pilot stats awards rank by, from the match's kill events: <c>kills</c>, <c>deaths</c>,
    /// <c>killStreak</c> (most kills in one life) and <c>survivalTime</c> (longest life, in seconds). Pilots are keyed by
    /// <see cref="ResultPilot.Id"/>. Stats it doesn't record (e.g. accuracy) are reported as missing, so their awards
    /// aren't handed out.
    /// <para>
    /// King of the Hill, from <see cref="MatchContext.HillHeld"/> (one event per ship inside a held hill per physics
    /// step) and <see cref="MatchContext.HillStatusChanged"/>: <c>zoneTime</c> (total seconds the pilot was inside a hill
    /// its side held), <c>zoneHoldTime</c> (longest unbroken stretch of that, in seconds) and <c>zoneSteals</c> (times the
    /// pilot's side took the hill straight from another scorer, contest in between included).
    /// </para>
    /// </summary>
    public sealed class MatchStatsRecorder : IMatchStats
    {
        public const string Kills = "kills";
        public const string Deaths = "deaths";
        public const string KillStreak = "killStreak";
        public const string SurvivalTime = "survivalTime";
        public const string ZoneTime = "zoneTime";
        public const string ZoneHoldTime = "zoneHoldTime";
        public const string ZoneSteals = "zoneSteals";

        // A hold counts as unbroken while the gap between held steps is under this many step lengths.
        private const float HoldGapSteps = 1.5f;

        private sealed class PilotStats
        {
            public int Kills;
            public int Deaths;
            public int Streak;
            public int BestStreak;
            public float LifeStart;
            public float LongestLife;
            public float ZoneTime;
            public float HoldRun;
            public float LongestHold;
            public float LastHeldAt = float.NegativeInfinity;
            public int ZoneSteals;
        }

        private readonly Dictionary<int, PilotStats> m_Pilots = new();
        private MatchContext m_Match;
        private float m_StartTime;
        private float m_EndTime = -1f;

        /// <summary>Starts recording at GO. Lives are measured from here.</summary>
        public void Start(MatchContext match)
        {
            Stop();
            m_Pilots.Clear();
            m_Match = match;
            m_StartTime = Time.time;
            m_EndTime = -1f;
            if (m_Match != null)
            {
                m_Match.ShipKilled += OnShipKilled;
                m_Match.HillHeld += OnHillHeld;
                m_Match.HillStatusChanged += OnHillStatusChanged;
            }
        }

        /// <summary>Stops recording at the end of the match. Lives still going end here.</summary>
        public void Stop()
        {
            if (m_Match != null)
            {
                m_Match.ShipKilled -= OnShipKilled;
                m_Match.HillHeld -= OnHillHeld;
                m_Match.HillStatusChanged -= OnHillStatusChanged;
            }
            m_Match = null;
            if (m_EndTime < 0f)
                m_EndTime = Time.time;
        }

        public bool TryGetStat(string statId, int pilotId, out float value)
        {
            var stats = Get(pilotId, create: false);
            switch (statId)
            {
                case Kills:
                    value = stats?.Kills ?? 0;
                    return true;
                case Deaths:
                    value = stats?.Deaths ?? 0;
                    return true;
                case KillStreak:
                    value = stats != null ? Mathf.Max(stats.BestStreak, stats.Streak) : 0;
                    return true;
                case SurvivalTime:
                    float end = m_EndTime >= 0f ? m_EndTime : Time.time;
                    float lifeStart = stats?.LifeStart ?? m_StartTime;
                    value = Mathf.Max(stats?.LongestLife ?? 0f, end - lifeStart);
                    return true;
                case ZoneTime:
                    value = stats?.ZoneTime ?? 0f;
                    return true;
                case ZoneHoldTime:
                    value = stats != null ? Mathf.Max(stats.LongestHold, stats.HoldRun) : 0f;
                    return true;
                case ZoneSteals:
                    value = stats?.ZoneSteals ?? 0;
                    return true;
                default:
                    value = 0f;
                    return false;
            }
        }

        private void OnShipKilled(PlayerKilledEvent killed)
        {
            float now = Time.time;
            if (TryGetPilotId(killed.VictimId, out int victimId))
            {
                var victim = Get(victimId, create: true);
                victim.Deaths++;
                victim.BestStreak = Mathf.Max(victim.BestStreak, victim.Streak);
                victim.Streak = 0;
                victim.LongestLife = Mathf.Max(victim.LongestLife, now - victim.LifeStart);
                // The next life is counted from the death, respawn delay included.
                victim.LifeStart = now;
            }

            if (killed.KillerId == PlayerKilledEvent.NoKiller || killed.KillerId == killed.VictimId ||
                !TryGetPilotId(killed.KillerId, out int killerId))
                return;
            var killer = Get(killerId, create: true);
            killer.Kills++;
            killer.Streak++;
        }

        private void OnHillHeld(HillHeldEvent held)
        {
            if (TryGetPilotId(held.ShipId, out int pilotId))
                RecordHold(pilotId, held.Seconds, Time.fixedTime);
        }

        /// <summary>
        /// Adds <paramref name="seconds"/> of hill time for pilot <paramref name="pilotId"/> at time <paramref name="now"/>.
        /// Holds continue while calls come at most about a step apart; a longer gap starts a new hold.
        /// </summary>
        public void RecordHold(int pilotId, float seconds, float now)
        {
            if (seconds <= 0f)
                return;
            var stats = Get(pilotId, create: true);
            stats.ZoneTime += seconds;
            bool unbroken = now - stats.LastHeldAt <= seconds * HoldGapSteps + 1e-4f;
            if (!unbroken)
            {
                stats.LongestHold = Mathf.Max(stats.LongestHold, stats.HoldRun);
                stats.HoldRun = 0f;
            }
            stats.HoldRun += seconds;
            stats.LastHeldAt = now;
        }

        private void OnHillStatusChanged(HillStatusEvent status)
        {
            if (status.Status != HillStatus.Captured || status.PreviousHolderShipId < 0 || status.HolderShipId < 0 ||
                m_Match == null)
                return;
            // A steal: the hill went from one scorer to a different one without emptying in between.
            if (m_Match.TryGetScorer(status.HolderShipId, out var holder) &&
                m_Match.TryGetScorer(status.PreviousHolderShipId, out var previous) && holder == previous)
                return;
            if (TryGetPilotId(status.HolderShipId, out int pilotId))
                Get(pilotId, create: true).ZoneSteals++;
        }

        private bool TryGetPilotId(int shipId, out int pilotId)
        {
            pilotId = 0;
            return m_Match != null && m_Match.TryGetScoreable(shipId, out var scoreable) &&
                   ResultPilot.TryGetId(scoreable, out pilotId);
        }

        private PilotStats Get(int pilotId, bool create)
        {
            if (m_Pilots.TryGetValue(pilotId, out var stats) || !create)
                return stats;
            stats = new PilotStats { LifeStart = m_StartTime };
            m_Pilots.Add(pilotId, stats);
            return stats;
        }
    }
}
