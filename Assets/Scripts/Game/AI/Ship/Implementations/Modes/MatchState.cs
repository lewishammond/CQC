using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Match;
using Game.Player;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// The match as bots see it: clock, score limit and every scorer's score. Read lazily and cached once per frame,
    /// so any number of bots and graph nodes can ask without cost. Everything is public knowledge (players see it on
    /// the HUD). Outside a match the clock is unlimited and there are no scores.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class MatchState
    {
        private static readonly Dictionary<IScoreable, float> s_Scores = new();
        private static int s_Frame = -1;
        private static IGameModeImplementation s_Mode;
        private static IMatchClock s_Clock;
        private static int s_ScoreLimit;

        /// <summary>The running game mode, or null.</summary>
        public static IGameModeImplementation Mode { get { Refresh(); return s_Mode; } }

        /// <summary>True when the match has a time limit.</summary>
        public static bool HasTimeLimit { get { Refresh(); return s_Clock != null && !s_Clock.IsUnlimited; } }

        /// <summary>Seconds left, or <see cref="float.PositiveInfinity"/> with no time limit.</summary>
        public static float SecondsLeft
        {
            get
            {
                Refresh();
                return s_Clock != null && !s_Clock.IsUnlimited ? Mathf.Max(0f, s_Clock.RemainingSeconds) : float.PositiveInfinity;
            }
        }

        /// <summary>Score needed to win (captures, kills or seconds held), or 0 when unlimited / unknown.</summary>
        public static int ScoreLimit { get { Refresh(); return s_ScoreLimit; } }

        /// <summary>True when the mode is a team mode.</summary>
        public static bool UsesTeams { get { Refresh(); return s_Mode != null && s_Mode.UsesTeams; } }

        /// <summary>The scorer that ship <paramref name="ship"/> scores for: its team in team modes, else its pilot.</summary>
        public static IScoreable ScorerOf(GameObject ship)
        {
            int id = CQC.Game.Ship.ShipOwner.IdOf(ship);
            return MatchContext.TryGetInstance(out MatchContext match) && match.TryGetScorer(id, out IScoreable scorer)
                ? scorer
                : null;
        }

        /// <summary>The score of <paramref name="scorer"/> (0 when unknown).</summary>
        public static float ScoreOf(IScoreable scorer)
        {
            Refresh();
            return scorer != null && s_Scores.TryGetValue(scorer, out float value) ? value : 0f;
        }

        /// <summary>The best score among everyone but <paramref name="scorer"/>, and who holds it (null if nobody).</summary>
        public static float BestOpponentScore(IScoreable scorer, out IScoreable leader)
        {
            Refresh();
            leader = null;
            float best = 0f;
            foreach (KeyValuePair<IScoreable, float> entry in s_Scores)
            {
                if (ReferenceEquals(entry.Key, scorer))
                    continue;
                if (leader == null || entry.Value > best)
                {
                    best = entry.Value;
                    leader = entry.Key;
                }
            }
            return best;
        }

        private static void Refresh()
        {
            int frame = Time.frameCount;
            if (frame == s_Frame)
                return;
            s_Frame = frame;

            s_Scores.Clear();
            s_Mode = null;
            s_Clock = null;
            s_ScoreLimit = 0;

            if (!MatchRunner.TryGetInstance(out MatchRunner runner) || runner.GameMode == null)
                return;

            s_Mode = runner.GameMode;
            s_Mode.TryGetRule(out s_Clock);
            if (s_Mode.TryGetRule(out CaptureLimitRule captures) && !captures.IsUnlimited)
                s_ScoreLimit = captures.CaptureLimit;
            else if (s_Mode.TryGetRule(out KillLimitRule kills) && !kills.IsUnlimited)
                s_ScoreLimit = kills.KillLimit;
            else if (s_Mode.TryGetRule(out HoldLimitRule hold) && !hold.IsUnlimited)
                s_ScoreLimit = Mathf.RoundToInt(hold.HoldSeconds);

            s_Mode.Scoreboard?.ReadScores(s_Scores);
        }
    }
}
