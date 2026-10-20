using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// The runtime form of a graph Utility node: preconditions gate, inputs are scored, the combiner merges them and
    /// the weight scales the result.
    /// </summary>
    [Serializable]
    public sealed class GraphUtility : IUtility
    {
        private const int MaxInputs = 64;

        [NoAutoStaticsCleanup] private static readonly IScoreCombiner s_DefaultCombiner = new MultiplyCompensatedCombiner();

        [SerializeField] private string name = "Utility";
        [SerializeField] private List<UtilityPreconditionEntry> preconditions = new();
        [SerializeField] private List<UtilityInput> inputs = new();
        [SerializeReference] private IScoreCombiner combiner = new MultiplyCompensatedCombiner();
        [Tooltip("Multiplies the combined score. Use to bias whole options against each other.")]
        [SerializeField, Min(0f)] private float weight = 1f;

        public GraphUtility() { }

        public GraphUtility(string name, IEnumerable<UtilityInput> inputs = null,
            IEnumerable<UtilityPreconditionEntry> preconditions = null, IScoreCombiner combiner = null, float weight = 1f)
        {
            this.name = name;
            if (inputs != null)
                this.inputs.AddRange(inputs);
            if (preconditions != null)
                this.preconditions.AddRange(preconditions);
            this.combiner = combiner ?? new MultiplyCompensatedCombiner();
            this.weight = weight;
        }

        public string Name => name;
        public int InputCount => Mathf.Min(inputs.Count, MaxInputs);
        public IReadOnlyList<UtilityInput> Inputs => inputs;
        public IReadOnlyList<UtilityPreconditionEntry> Preconditions => preconditions;
        public IScoreCombiner Combiner => combiner;
        public float Weight => weight;

        public float Evaluate(IUtilityBrain brain, UtilityScoreTrace trace)
        {
            for (int i = 0; i < preconditions.Count; i++)
            {
                if (!preconditions[i].IsMet(brain))
                {
                    trace.FailedPrecondition = i;
                    trace.Combined = 0f;
                    trace.Score = 0f;
                    return 0f;
                }
            }

            int count = Mathf.Min(InputCount, trace.InputCapacity);
            Span<WeightedScore> scores = stackalloc WeightedScore[count];
            for (int i = 0; i < count; i++)
            {
                UtilityInput input = inputs[i];
                float score = input.Evaluate(brain, ref trace.Input(i));
                scores[i] = new WeightedScore(score, input.Weight);
            }
            trace.InputCount = count;

            float combined = (combiner ?? s_DefaultCombiner).Combine(scores);
            trace.Combined = combined;
            trace.Score = combined * weight;
            return trace.Score;
        }
    }
}
