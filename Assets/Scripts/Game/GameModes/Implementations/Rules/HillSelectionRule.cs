using System;
using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.Props.Hill;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>
    /// King of the Hill's hill choice players can change: Fixed (the lowest-numbered hill all match) or Random (a random
    /// hill that moves to another once it has been held for "Hill moves after" seconds in total), plus how long each new
    /// hill stays locked before it scores. Pushes the settings into <see cref="HillRotation"/> when bound and picks the
    /// first hill when play begins.
    /// </summary>
    [Serializable]
    public sealed class HillSelectionRule : IModifiableRule, IMatchStartListener
    {
        public const string SelectionSettingId = "HillSelection";
        public const string MoveAfterSettingId = "HillMovesAfter";
        public const string ActivationDelaySettingId = "HillActivationDelay";

        [SerializeField, Tooltip("Fixed: the lowest-numbered hill all match. Random: the hill moves after a while.")]
        private HillSelection selection = HillSelection.Random;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString selectionLabel = new(TextTables.UI, "Rules.HillSelection");
        [SerializeField, Tooltip("Choice names in HillSelection order (Fixed, Random). Edit the text in the UI string table.")]
        private LocalizedString[] selectionNames = {
            new(TextTables.UI, "Rules.HillSelection.Fixed"),
            new(TextTables.UI, "Rules.HillSelection.Random"),
        };

        [Header("Random")]
        [SerializeField, Min(1f), Tooltip("Random: seconds a hill must be held (by anyone, in total) before it moves.")]
        private float moveAfterSeconds = 25f;
        [SerializeField, Min(1f), Tooltip("Shortest move time players can pick, in seconds.")]
        private float minMoveAfterSeconds = 10f;
        [SerializeField, Min(1f), Tooltip("Longest move time players can pick, in seconds.")]
        private float maxMoveAfterSeconds = 90f;
        [SerializeField, Min(1f), Tooltip("Step between move time choices, in seconds.")]
        private float stepMoveAfterSeconds = 5f;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString moveAfterLabel = new(TextTables.UI, "Rules.HillMovesAfter");

        [Header("Activation")]
        [SerializeField, Min(0f), Tooltip("Seconds a newly picked hill is shown but locked before it scores. 0 = straight away.")]
        private float activationDelaySeconds = 5f;
        [SerializeField, Min(0f), Tooltip("Longest activation delay players can pick, in seconds.")]
        private float maxActivationDelaySeconds = 15f;
        [SerializeField, Tooltip("Row label in the rules dialog. Edit the text in the UI string table.")]
        private LocalizedString activationDelayLabel = new(TextTables.UI, "Rules.HillActivationDelay");
        [SerializeField, Tooltip("Shown instead of 00:00 for no wait. Edit the text in the UI string table.")]
        private LocalizedString instantText = new(TextTables.UI, "Rules.Instant");

        [NonSerialized] private int m_Seed;

        public HillSelection Selection => selection;
        public float MoveAfterSeconds => moveAfterSeconds;
        public float ActivationDelaySeconds => activationDelaySeconds;

        /// <summary>Non-zero makes the Random order repeatable (tests, simulations); 0 picks at random.</summary>
        public int Seed
        {
            get => m_Seed;
            set => m_Seed = value;
        }

        public void GetSettings(List<RuleSetting> results)
        {
            results.Add(RuleSetting.Choice(SelectionSettingId, selectionLabel, selectionNames,
                () => selection, v => selection = v));
            // The dialog shows every setting; this one only matters for Random.
            results.Add(RuleSetting.Time(MoveAfterSettingId, moveAfterLabel, minMoveAfterSeconds, maxMoveAfterSeconds,
                stepMoveAfterSeconds, () => moveAfterSeconds, v => moveAfterSeconds = v));
            results.Add(RuleSetting.Time(ActivationDelaySettingId, activationDelayLabel, 0f, maxActivationDelaySeconds, 1f,
                () => activationDelaySeconds, v => activationDelaySeconds = v)
                .WithZeroLabel(instantText));
        }

        // Hills spawned after this (from the level's markers) stay hidden until play begins.
        public void Bind(MatchRuleContext ctx)
            => HillRotation.Configure(selection, moveAfterSeconds, activationDelaySeconds, m_Seed);

        public void OnMatchStarted(MatchRuleContext ctx) => HillRotation.Begin();

        public void Unbind(MatchRuleContext ctx) => HillRotation.ClearConfiguration();
    }
}
