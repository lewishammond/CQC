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
    /// </summary>
    public sealed class MatchStatsRecorder : IMatchStats
    {
        public const string Kills = "kills";
        public const string Deaths = "deaths";
        public const string KillStreak = "killStreak";
        public const string SurvivalTime = "survivalTime";

        private sealed class PilotStats
        {
            public int Kills;
            public int Deaths;
            public int Streak;
            public int BestStreak;
            public float LifeStart;
            public float LongestLife;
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
                m_Match.ShipKilled += OnShipKilled;
        }

        /// <summary>Stops recording at the end of the match. Lives still going end here.</summary>
        public void Stop()
        {
            if (m_Match != null)
                m_Match.ShipKilled -= OnShipKilled;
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
