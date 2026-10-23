using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI.Utility.Definitions
{
    /// <summary>A decision layer (Movement, Shoot, Plan…): the utilities it chooses between. Highest score wins.</summary>
    [Serializable]
    public sealed class BrainDefinition
    {
        [SerializeField] private UtilityBrainId id;
        [Tooltip("Indices into the graph's utilities.")]
        [SerializeField] private List<int> options = new();
        [Tooltip("The current winner's score is multiplied by (1 + momentum) to stop the brain flip-flopping.")]
        [SerializeField, Min(0f)] private float momentum = 0.1f;
        [Tooltip("Options must reach this score to win; below it the brain has no winner.")]
        [SerializeField, Min(0f)] private float minimumScore = 0.01f;
        [Tooltip("Seconds between evaluations. 0 evaluates every frame.")]
        [SerializeField, Min(0f)] private float tickInterval;
        [Tooltip("0 always picks the best option. 0.1 picks at random between options within 10% of the best.")]
        [SerializeField, Range(0f, 1f)] private float variety;
        [SerializeField, HideInInspector] private Hash128 nodeId;

        public BrainDefinition() { }

        public BrainDefinition(UtilityBrainId id, IEnumerable<int> options, float momentum = 0.1f,
            float minimumScore = 0.01f, float tickInterval = 0f, float variety = 0f)
        {
            this.id = id;
            if (options != null)
                this.options.AddRange(options);
            this.momentum = momentum;
            this.minimumScore = minimumScore;
            this.tickInterval = tickInterval;
            this.variety = Mathf.Clamp01(variety);
        }

        public UtilityBrainId Id => id;
        public IReadOnlyList<int> Options => options;
        public float Momentum => momentum;
        public float MinimumScore => minimumScore;
        public float TickInterval => tickInterval;

        /// <summary>How far below the best score (as a fraction) an option can be and still be picked at random.</summary>
        public float Variety => variety;

        /// <summary>Graph node this brain was compiled from; set by the importer.</summary>
        public Hash128 NodeId { get => nodeId; set => nodeId = value; }
    }
}
