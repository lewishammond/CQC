using System;
using System.Collections.Generic;
using Game.Player;
using UnityEngine;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// King of the Hill scoring: the scorer holding a hill alone (its pilot, or its team in team modes) gains
    /// <see cref="PointsPerSecond"/> for every second held, so with 1 point per second the score is the seconds held.
    /// Listens to <see cref="MatchContext.HillHeld"/> and credits only each scorer's lead ship, so teammates inside together
    /// score once. Held time is banked per scorer and added to the scoreboard in whole points only (the fraction carries
    /// over, also across breaks in the hold), so score listeners see one change per point rather than one per physics
    /// step. Needs a <see cref="FloatScoreboard"/>.
    /// </summary>
    [Serializable]
    public sealed class ScoreOnHold : IMatchRule
    {
        [SerializeField, Min(0f), Tooltip("Points for each second a scorer holds the hill alone.")]
        private float pointsPerSecond = 1f;

        [NonSerialized] private FloatScoreboard m_Scores;
        [NonSerialized] private MatchContext m_Match;
        [NonSerialized] private Dictionary<IScoreable, float> m_Banked;

        public float PointsPerSecond => pointsPerSecond;

        /// <summary>Points <paramref name="scorer"/> has earned that are not on the scoreboard yet (always below 1).</summary>
        public float BankedPoints(IScoreable scorer)
            => m_Banked != null && scorer != null && m_Banked.TryGetValue(scorer, out float banked) ? banked : 0f;

        public void Bind(MatchRuleContext ctx)
        {
            m_Scores = ctx.GetScoreboard<FloatScoreboard>();
            m_Match = ctx.Match;
            m_Banked ??= new Dictionary<IScoreable, float>();
            m_Banked.Clear();
            m_Match.HillHeld += OnHillHeld;
        }

        public void Unbind(MatchRuleContext ctx)
        {
            ctx.Match.HillHeld -= OnHillHeld;
            m_Banked?.Clear();
            m_Scores = null;
            m_Match = null;
        }

        private void OnHillHeld(HillHeldEvent e)
        {
            if (!e.IsLead || e.Seconds <= 0f || pointsPerSecond <= 0f)
                return;
            if (!m_Match.TryGetScorer(e.ShipId, out IScoreable scorer))
                return;

            m_Banked.TryGetValue(scorer, out float banked);
            banked += e.Seconds * pointsPerSecond;
            // A tiny tolerance so 50 steps of 0.02 s add up to a whole second despite float rounding.
            float whole = Mathf.Floor(banked + 1e-4f);
            if (whole >= 1f) {
                banked = Mathf.Max(0f, banked - whole);
                m_Banked[scorer] = banked;
                m_Scores.Add(scorer, whole);
            } else {
                m_Banked[scorer] = banked;
            }
        }
    }
}
