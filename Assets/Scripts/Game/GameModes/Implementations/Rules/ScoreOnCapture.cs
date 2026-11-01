using System;
using Game.Player;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// Capture the Flag scoring: each flag a ship brings home scores for its team (or its pilot outside team modes).
    /// Listens to <see cref="MatchContext.FlagCaptured"/>. Needs an <see cref="IntScoreboard"/>.
    /// </summary>
    [Serializable]
    public sealed class ScoreOnCapture : IMatchRule
    {
        [SerializeField, Tooltip("Points for each flag captured.")]
        private int capturePoints = 1;

        [NonSerialized] private IntScoreboard m_Scores;
        [NonSerialized] private MatchContext m_Match;

        public int CapturePoints => capturePoints;

        public void Bind(MatchRuleContext ctx)
        {
            m_Scores = ctx.GetScoreboard<IntScoreboard>();
            m_Match = ctx.Match;
            m_Match.FlagCaptured += OnFlagCaptured;
        }

        public void Unbind(MatchRuleContext ctx)
        {
            ctx.Match.FlagCaptured -= OnFlagCaptured;
            m_Scores = null;
            m_Match = null;
        }

        private void OnFlagCaptured(FlagCapturedEvent e)
        {
            // In team modes this is the carrier's team, so every member's captures add up together.
            if (m_Match.TryGetScorer(e.ShipId, out IScoreable scorer))
                m_Scores.Add(scorer, capturePoints);
        }
    }
}
