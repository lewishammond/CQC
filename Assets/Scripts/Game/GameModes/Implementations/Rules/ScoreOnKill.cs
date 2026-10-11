using System;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    [Serializable]
    public sealed class ScoreOnKill : IMatchRule
    {
        [SerializeField] private int killPoints = 1;
        [SerializeField] private int suicidePoints = -1;

        [NonSerialized] private IntScoreboard<int> m_Scores;

        public void Bind(MatchRuleContext ctx)
        {
            m_Scores = ctx.GetScoreboard<IntScoreboard<int>>();
            ctx.Match.PlayerKilled += OnPlayerKilled;
        }

        public void Unbind(MatchRuleContext ctx)
        {
            ctx.Match.PlayerKilled -= OnPlayerKilled;
            m_Scores = null;
        }

        private void OnPlayerKilled(PlayerKilledEvent e)
        {
            if (e.IsSuicide)
                m_Scores.Add(e.VictimId, suicidePoints);
            else
                m_Scores.Add(e.KillerId, killPoints);
        }
    }
}
