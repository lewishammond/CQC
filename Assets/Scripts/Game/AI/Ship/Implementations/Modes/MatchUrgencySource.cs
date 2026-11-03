using Game.Player;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// How desperate this bot is, 0..1: rises over the last stretch of a timed match, much more so when its side is
    /// behind. Feeds the pilot as <see cref="ShipPilotContext.Boldness"/> and the graph through the Match Urgency
    /// value. Lives beside the <see cref="AIShipPilot"/>; the bot installer adds it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MatchUrgencySource : MonoBehaviour, IShipBoldnessSource
    {
        [SerializeField, Min(1f), Tooltip("Urgency starts building this many seconds before the clock runs out.")]
        private float lateSeconds = 90f;

        [SerializeField, Range(0f, 1f), Tooltip("Urgency at the final second when the scores are level.")]
        private float levelUrgency = 0.4f;

        [SerializeField, Min(1f), Tooltip("Score gap that counts as hopelessly behind when the mode has no score limit (or a large one).")]
        private float bigDeficit = 3f;

        [SerializeField, Range(0f, 1f), Tooltip("Urgency already present when behind with lots of time left, as a fraction of the late value.")]
        private float earlyBehindShare = 0.15f;

        private int m_Frame = -1;
        private float m_Urgency;
        private float m_Deficit;

        /// <summary>0 = calm, 1 = all-in.</summary>
        public float Urgency { get { Refresh(); return m_Urgency; } }

        /// <summary>How far behind the best opponent this bot's side is, 0 = level or ahead, 1 = a big deficit.</summary>
        public float Deficit { get { Refresh(); return m_Deficit; } }

        public float Boldness => Urgency;

        private void Refresh()
        {
            int frame = Time.frameCount;
            if (frame == m_Frame)
                return;
            m_Frame = frame;

            IScoreable self = MatchState.ScorerOf(gameObject);
            float gap = MatchState.BestOpponentScore(self, out _) - MatchState.ScoreOf(self);
            int limit = MatchState.ScoreLimit;
            // A deficit is judged against what's left to win: 2 behind in a first-to-3 is dire, in a first-to-50 not.
            float scale = limit > 0 ? Mathf.Min(bigDeficit, Mathf.Max(1f, limit * 0.5f)) : bigDeficit;
            m_Deficit = Mathf.Clamp01(gap / scale);
            m_Urgency = Evaluate(MatchState.SecondsLeft, m_Deficit);
        }

        /// <summary>The urgency curve: lateness × (level share … 1 as the deficit grows), plus a little when behind early.</summary>
        public float Evaluate(float secondsLeft, float deficit)
        {
            float lateness = float.IsInfinity(secondsLeft) ? 0f : 1f - Mathf.Clamp01(secondsLeft / lateSeconds);
            lateness = lateness * lateness * (3f - 2f * lateness); // ease in, so the last seconds count most
            float late = lateness * Mathf.Lerp(levelUrgency, 1f, deficit);
            float early = deficit * earlyBehindShare;
            return Mathf.Clamp01(Mathf.Max(late, early));
        }
    }
}
