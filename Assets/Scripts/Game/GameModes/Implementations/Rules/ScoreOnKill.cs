using System;
using Game.Player;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    [Serializable]
    public sealed class ScoreOnKill : IMatchRule
    {
        [SerializeField] private int killPoints = 1;
        [SerializeField] private int suicidePoints = -1;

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
            else
                AddScore(e.KillerId, killPoints);
        }

        private void AddScore(int shipId, int points)
        {
            if (m_Match.TryGetScoreable(shipId, out IScoreable scoreable))
                m_Scores.Add(scoreable, points);
        }
    }
}
