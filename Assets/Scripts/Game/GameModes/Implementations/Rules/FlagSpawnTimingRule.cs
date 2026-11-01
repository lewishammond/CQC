using System;
using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.Props.CTF;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// Capture the Flag timings players can change: how long after play starts the flags first spawn, and how long a
    /// captured flag stays hidden at its base before it respawns. Pushes both into every <see cref="FlagBase"/> when
    /// bound and starts the first countdown when play begins.
    /// </summary>
    [Serializable]
    public sealed class FlagSpawnTimingRule : IModifiableRule, IMatchStartListener
    {
        public const string FirstSpawnSettingId = "FlagFirstSpawnDelay";
        public const string RespawnSettingId = "FlagRespawnCooldown";

        [Header("First spawn")]
        [SerializeField, Min(0f), Tooltip("Seconds from the start of play to the flags first spawning. 0 = straight away.")]
        private float firstSpawnSeconds = 5f;
        [SerializeField, Min(0f), Tooltip("Longest first-spawn delay players can pick, in seconds.")]
        private float maxFirstSpawnSeconds = 15f;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString firstSpawnLabel = new(TextTables.UI, "Rules.FlagFirstSpawnDelay");

        [Header("Respawn after capture")]
        [SerializeField, Min(0f), Tooltip("Seconds a captured flag stays hidden at its base before it respawns. 0 = straight away.")]
        private float respawnSeconds = 5f;
        [SerializeField, Min(0f), Tooltip("Longest respawn cooldown players can pick, in seconds.")]
        private float maxRespawnSeconds = 20f;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString respawnLabel = new(TextTables.UI, "Rules.FlagRespawnCooldown");

        [SerializeField, Min(1f), Tooltip("Step between choices for both timings, in seconds.")]
        private float stepSeconds = 1f;
        [SerializeField, Tooltip("Shown instead of 00:00 for no wait. Edit the text in the UI string table.")]
        private LocalizedString instantText = new(TextTables.UI, "Rules.Instant");

        public float FirstSpawnSeconds => firstSpawnSeconds;
        public float RespawnSeconds => respawnSeconds;

        public void GetSettings(List<RuleSetting> results)
        {
            results.Add(RuleSetting.Time(FirstSpawnSettingId, firstSpawnLabel, 0f, maxFirstSpawnSeconds, stepSeconds,
                () => firstSpawnSeconds, v => firstSpawnSeconds = v)
                .WithZeroLabel(instantText));
            results.Add(RuleSetting.Time(RespawnSettingId, respawnLabel, 0f, maxRespawnSeconds, stepSeconds,
                () => respawnSeconds, v => respawnSeconds = v)
                .WithZeroLabel(instantText));
        }

        // Bases spawned after this (from the level's markers) pick the timings up too, and wait for play to begin.
        public void Bind(MatchRuleContext ctx) => FlagBase.Configure(firstSpawnSeconds, respawnSeconds);

        public void OnMatchStarted(MatchRuleContext ctx) => FlagBase.BeginInitialSpawn();

        public void Unbind(MatchRuleContext ctx) => FlagBase.ClearConfiguration();
    }
}
