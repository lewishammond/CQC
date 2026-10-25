using System;
using System.Collections.Generic;
using CQC.Game.Localization;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>Tracks match time against a limit players can change. The game mode decides what happens when it expires.</summary>
    [Serializable]
    public sealed class TimeLimitRule : IModifiableRule, IMatchStartListener, IMatchClock
    {
        public const string SettingId = "TimeLimit";

        [SerializeField, Min(1f), Tooltip("Match length in seconds.")]
        private float durationSeconds = 300f;
        [SerializeField, Min(1f), Tooltip("Shortest time players can pick, in seconds.")]
        private float minSeconds = 60f;
        [SerializeField, Min(1f), Tooltip("Longest time players can pick, in seconds.")]
        private float maxSeconds = 1200f;
        [SerializeField, Min(1f), Tooltip("Step between choices, in seconds.")]
        private float stepSeconds = 60f;
        [SerializeField, Tooltip("No time limit. A mode with a kill limit too can't have both unlimited.")]
        private bool unlimited;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString labelText = new(TextTables.UI, "Rules.TimeLimit");

        [NonSerialized] private float m_StartTime;
        [NonSerialized] private bool m_IsRunning;

        public bool IsUnlimited => unlimited;
        public float DurationSeconds => durationSeconds;
        public float ElapsedSeconds => m_IsRunning ? Time.time - m_StartTime : 0f;
        public float RemainingSeconds => unlimited ? float.PositiveInfinity : Mathf.Max(0f, durationSeconds - ElapsedSeconds);
        public bool IsExpired => m_IsRunning && !unlimited && ElapsedSeconds >= durationSeconds;

        public void GetSettings(List<RuleSetting> results)
            => results.Add(RuleSetting.Time(SettingId, labelText, minSeconds, maxSeconds, stepSeconds,
                () => durationSeconds, v => durationSeconds = v)
                .WithUnlimited(() => unlimited, v => unlimited = v, MatchEndLimits.Group));

        public void Bind(MatchRuleContext ctx)
        {
        }

        // The clock starts when play begins, so the match intro and countdown don't eat into the limit.
        public void OnMatchStarted(MatchRuleContext ctx)
        {
            m_StartTime = Time.time;
            m_IsRunning = true;
        }

        public void Unbind(MatchRuleContext ctx)
        {
            m_IsRunning = false;
        }
    }
}
