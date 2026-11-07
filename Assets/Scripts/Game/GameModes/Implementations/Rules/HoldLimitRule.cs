using System;
using System.Collections.Generic;
using CQC.Game.Localization;
using Game.Player;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// King of the Hill's win condition: reached once any scorer has held the hill for a total players can change, in
    /// seconds (with <see cref="ScoreOnHold"/> at 1 point per second the score is the seconds held). Needs a
    /// <see cref="FloatScoreboard"/>.
    /// </summary>
    [Serializable]
    public sealed class HoldLimitRule : IModifiableRule
    {
        public const string SettingId = "HoldLimit";

        [SerializeField, Min(1f), Tooltip("Seconds of holding (score) that win the match.")]
        private float holdSeconds = 100f;
        [SerializeField, Min(1f), Tooltip("Shortest limit players can pick, in seconds.")]
        private float minSeconds = 30f;
        [SerializeField, Min(1f), Tooltip("Longest limit players can pick, in seconds.")]
        private float maxSeconds = 300f;
        [SerializeField, Min(1f), Tooltip("Step between choices, in seconds.")]
        private float stepSeconds = 10f;
        [SerializeField, Tooltip("No hold limit. A mode with a time limit too can't have both unlimited.")]
        private bool unlimited;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString labelText = new(TextTables.UI, "Rules.HoldLimit");

        [NonSerialized] private FloatScoreboard m_Scores;
        [NonSerialized] private bool m_IsReached;

        public bool IsUnlimited => unlimited;

        /// <summary>The score (seconds held) that wins.</summary>
        public float HoldSeconds => holdSeconds;

        public bool IsReached => m_IsReached;

        public void GetSettings(List<RuleSetting> results)
            => results.Add(RuleSetting.Time(SettingId, labelText, minSeconds, maxSeconds, stepSeconds,
                () => holdSeconds, v => holdSeconds = v)
                .WithUnlimited(() => unlimited, v => unlimited = v, MatchEndLimits.Group));

        public void Bind(MatchRuleContext ctx)
        {
            m_IsReached = false;
            m_Scores = ctx.GetScoreboard<FloatScoreboard>();
            m_Scores.ScoreChanged += OnScoreChanged;
        }

        public void Unbind(MatchRuleContext ctx)
        {
            if (m_Scores != null)
                m_Scores.ScoreChanged -= OnScoreChanged;
            m_Scores = null;
        }

        private void OnScoreChanged(IScoreable _, float score)
        {
            if (!unlimited && score >= holdSeconds)
                m_IsReached = true;
        }
    }
}
