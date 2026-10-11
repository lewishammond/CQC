using System;
using System.Collections.Generic;
using CQC.Game.Localization;
using Game.Player;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>Reached once any pilot's score hits a limit players can change. Needs an <see cref="IntScoreboard"/>.</summary>
    [Serializable]
    public sealed class KillLimitRule : IModifiableRule
    {
        public const string SettingId = "KillLimit";

        [SerializeField, Min(1)] private int killLimit = 20;
        [SerializeField, Min(1), Tooltip("Lowest limit players can pick.")] private int minKills = 5;
        [SerializeField, Min(1), Tooltip("Highest limit players can pick.")] private int maxKills = 100;
        [SerializeField, Min(1), Tooltip("Step between choices.")] private int stepKills = 5;
        [SerializeField, Tooltip("No kill limit (the default). A mode with a time limit too can't have both unlimited.")]
        private bool unlimited = true;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString labelText = new(TextTables.UI, "Rules.KillLimit");

        [NonSerialized] private IntScoreboard m_Scores;
        [NonSerialized] private bool m_IsReached;

        public bool IsUnlimited => unlimited;
        public int KillLimit => killLimit;
        public bool IsReached => m_IsReached;

        public void GetSettings(List<RuleSetting> results)
            => results.Add(RuleSetting.Integer(SettingId, labelText, minKills, maxKills, stepKills,
                () => killLimit, v => killLimit = v)
                .WithUnlimited(() => unlimited, v => unlimited = v, MatchEndLimits.Group));

        public void Bind(MatchRuleContext ctx)
        {
            m_IsReached = false;
            m_Scores = ctx.GetScoreboard<IntScoreboard>();
            m_Scores.ScoreChanged += OnScoreChanged;
        }

        public void Unbind(MatchRuleContext ctx)
        {
            if (m_Scores != null)
                m_Scores.ScoreChanged -= OnScoreChanged;
            m_Scores = null;
        }

        private void OnScoreChanged(IScoreable _, int score)
        {
            if (!unlimited && score >= killLimit)
                m_IsReached = true;
        }
    }
}
