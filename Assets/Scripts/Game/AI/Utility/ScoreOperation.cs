using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    public enum ScoreOperationKind
    {
        Min,
        Max,
        Mean,
    }

    /// <summary>
    /// Merges several scored inputs into one 0..1 score (Min, Max or Mean), so it can feed a utility like any Value.
    /// Inputs can themselves be operations.
    /// </summary>
    [Serializable]
    public sealed class ScoreOperation : IUtilityValueProvider
    {
        [SerializeField] private ScoreOperationKind kind;
        [SerializeField] private List<UtilityInput> inputs = new();

        public ScoreOperation() { }

        public ScoreOperation(ScoreOperationKind kind, IEnumerable<UtilityInput> inputs)
        {
            this.kind = kind;
            if (inputs != null)
                this.inputs.AddRange(inputs);
        }

        public ScoreOperationKind Kind => kind;
        public IReadOnlyList<UtilityInput> Inputs => inputs;

        /// <summary>The merged score; 0 with no inputs.</summary>
        public float GetValue(IUtilityBrain brain)
        {
            if (inputs.Count == 0)
                return 0f;
            var trace = new InputTrace();
            float result = inputs[0].Evaluate(brain, ref trace);
            for (int i = 1; i < inputs.Count; i++)
            {
                float score = inputs[i].Evaluate(brain, ref trace);
                result = kind switch
                {
                    ScoreOperationKind.Min => Mathf.Min(result, score),
                    ScoreOperationKind.Max => Mathf.Max(result, score),
                    _ => result + score,
                };
            }
            return kind == ScoreOperationKind.Mean ? result / inputs.Count : result;
        }
    }
}
