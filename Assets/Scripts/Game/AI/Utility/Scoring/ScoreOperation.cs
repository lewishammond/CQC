using System;
using System.Collections.Generic;
using UnityEngine;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Scoring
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

        /// <summary>Inputs at every depth below this operation.</summary>
        public int NestedCount
        {
            get
            {
                int count = inputs.Count;
                foreach (UtilityInput input in inputs)
                    count += input.NestedCount;
                return count;
            }
        }

        /// <summary>The merged score; 0 with no inputs.</summary>
        public float GetValue(IUtilityBrain brain)
        {
            int nested = 0;
            return Evaluate(brain, null, ref nested);
        }

        /// <summary>The merged score, recording each input into <paramref name="owner"/>'s nested traces, depth first.</summary>
        public float Evaluate(IUtilityBrain brain, UtilityScoreTrace owner, ref int nested)
        {
            if (inputs.Count == 0)
                return 0f;
            float result = 0f;
            for (int i = 0; i < inputs.Count; i++)
            {
                int slot = nested++;
                var scratch = new InputTrace();
                float score = owner != null && slot < owner.NestedCapacity
                    ? inputs[i].Evaluate(brain, ref owner.Nested(slot), owner, ref nested)
                    : inputs[i].Evaluate(brain, ref scratch, owner, ref nested);
                result = i == 0 ? score : kind switch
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
