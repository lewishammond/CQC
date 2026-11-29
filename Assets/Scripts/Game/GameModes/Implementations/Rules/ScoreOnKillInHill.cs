using System;
using CQC.Game.Props.Hill;
using Game.Player;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// King of the Hill bonus: a kill where the killer or the victim was inside a live hill adds
    /// <see cref="BonusPoints"/> to the killer's scorer, so fighting for the hill pays more than hovering in it.
    /// Suicides and team kills score nothing. Needs a <see cref="FloatScoreboard"/> (the one <see cref="ScoreOnHold"/> uses).
    /// </summary>
    [Serializable]
    public sealed class ScoreOnKillInHill : IMatchRule
    {
        [SerializeField, Min(0f), Tooltip("Points for a kill made in a hill, or of a ship in a hill (1 point = 1 second held).")]
        private float bonusPoints = 3f;

        [NonSerialized] private FloatScoreboard m_Scores;
        [NonSerialized] private MatchContext m_Match;

        public float BonusPoints => bonusPoints;

        public void Bind(MatchRuleContext ctx)
        {
            m_Scores = ctx.GetScoreboard<FloatScoreboard>();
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
            if (bonusPoints <= 0f || e.IsSuicide || m_Match.AreTeammates(e.KillerId, e.VictimId))
                return;
            if (!HillZone.IsInAnyHill(e.KillerId) && !HillZone.IsInAnyHill(e.VictimId))
                return;
            if (m_Match.TryGetScorer(e.KillerId, out IScoreable scorer))
                m_Scores.Add(scorer, bonusPoints);
        }
    }
}
