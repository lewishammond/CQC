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

        public void Bind(MatchRuleContext ctx)
        {
            m_Scores = ctx.GetScoreboard<IntScoreboard>();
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
                AddScore(e.VictimId, suicidePoints);
            else
                AddScore(e.KillerId, killPoints);
        }

        private void AddScore(int playerId, int points)
        {
            if (IPlayerDatabase.Get().TryGetPlayer(playerId, out IPlayer player))
                m_Scores.Add(player, points);
        }
    }
}
