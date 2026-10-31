using System;
using Game.Player;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    [Serializable]
    public sealed class ScoreOnKill : IMatchRule
    {
        [SerializeField] private int killPoints = 1;
        [SerializeField] private int suicidePoints = 0;
        [Tooltip("Team modes: points for killing a teammate (only possible with friendly fire on). 0 or negative.")]
        [SerializeField] private int teamKillPoints = 0;

        [NonSerialized] private IntScoreboard m_Scores;
        [NonSerialized] private MatchContext m_Match;

        public void Bind(MatchRuleContext ctx)
        {
            m_Scores = ctx.GetScoreboard<IntScoreboard>();
            m_Match = ctx.Match;
            m_Match.ShipKilled += OnShipKilled;
        }

        public void Unbind(MatchRuleContext ctx)
        {
            ctx.Match.ShipKilled -= OnShipKilled;
            m_Scores = null;
            m_Match = null;
        }

        private void OnShipKilled(PlayerKilledEvent e)
        {
            if (e.IsSuicide)
                AddScore(e.VictimId, suicidePoints);
            else if (m_Match.AreTeammates(e.KillerId, e.VictimId))
                AddScore(e.KillerId, teamKillPoints);
            else
                AddScore(e.KillerId, killPoints);
        }

        private void AddScore(int shipId, int points)
        {
            // In team modes this is the killer's team, so every member's kills add up together.
            if (m_Match.TryGetScorer(shipId, out IScoreable scorer))
                m_Scores.Add(scorer, points);
        }
    }
}
