using System;
using System.Collections.Generic;
using CQC.Game.Localization;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>How long a dead ship waits to respawn, which players can change; 0 is instant.</summary>
    [Serializable]
    public sealed class RespawnTimeRule : IRespawnTimeRule, IModifiableRule
    {
        public const string SettingId = "RespawnTime";

        [SerializeField, Min(0f), Tooltip("Seconds from death to respawn. 0 = instant.")]
        private float respawnSeconds = 3f;
        [SerializeField, Min(0f), Tooltip("Shortest time players can pick, in seconds. 0 offers Instant.")]
        private float minSeconds;
        [SerializeField, Min(0f), Tooltip("Longest time players can pick, in seconds.")]
        private float maxSeconds = 10f;
        [SerializeField, Min(1f), Tooltip("Step between choices, in seconds.")]
        private float stepSeconds = 1f;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString labelText = new(TextTables.UI, "Rules.RespawnTime");
        [SerializeField, Tooltip("Shown instead of 00:00 for an instant respawn. Edit the text in the UI string table.")]
        private LocalizedString instantText = new(TextTables.UI, "Rules.Instant");

        public float RespawnSeconds => respawnSeconds;

        public void GetSettings(List<RuleSetting> results)
            => results.Add(RuleSetting.Time(SettingId, labelText, minSeconds, maxSeconds, stepSeconds,
                () => respawnSeconds, v => respawnSeconds = v)
                .WithZeroLabel(instantText));

        public void Bind(MatchRuleContext ctx)
        {
        }

        public void Unbind(MatchRuleContext ctx)
        {
        }
    }
}
