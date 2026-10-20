using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>One choice a brain can make: a primary utility, optionally reshaped by a math chain.</summary>
    [Serializable]
    public sealed class BrainOption
    {
        [SerializeField] private int utility;
        [SerializeField] private ScoreProgram program = new();

        public BrainOption() { }

        public BrainOption(int utility, ScoreProgram program = null)
        {
            this.utility = utility;
            this.program = program ?? new ScoreProgram();
        }

        /// <summary>Index into <see cref="UtilityGraphAsset.Utilities"/>; this option's identity.</summary>
        public int Utility => utility;
        public ScoreProgram Program => program;
    }

    /// <summary>A decision layer (Movement, Shoot, Plan…): its options and how it picks between them.</summary>
    [Serializable]
    public sealed class BrainDefinition
    {
        [SerializeField] private UtilityBrainId id;
        [SerializeField] private List<BrainOption> options = new();
        [SerializeReference] private IUtilitySelector selector = new HighestScoreSelector();
        [Tooltip("The current winner's score is multiplied by (1 + momentum) to stop the brain flip-flopping.")]
        [SerializeField, Min(0f)] private float momentum = 0.1f;
        [Tooltip("Options must reach this score to win; below it the brain has no winner.")]
        [SerializeField, Min(0f)] private float minimumScore = 0.01f;
        [Tooltip("Seconds between evaluations. 0 evaluates every frame.")]
        [SerializeField, Min(0f)] private float tickInterval;

        public BrainDefinition() { }

        public BrainDefinition(UtilityBrainId id, IEnumerable<BrainOption> options, IUtilitySelector selector = null,
            float momentum = 0.1f, float minimumScore = 0.01f, float tickInterval = 0f)
        {
            this.id = id;
            if (options != null)
                this.options.AddRange(options);
            this.selector = selector ?? new HighestScoreSelector();
            this.momentum = momentum;
            this.minimumScore = minimumScore;
            this.tickInterval = tickInterval;
        }

        public UtilityBrainId Id => id;
        public IReadOnlyList<BrainOption> Options => options;
        public IUtilitySelector Selector => selector;
        public float Momentum => momentum;
        public float MinimumScore => minimumScore;
        public float TickInterval => tickInterval;
    }
}
