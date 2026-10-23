using System;
using UnityEngine;
using CQC.Game.AI.Utility.Curves;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.AI.Utility.Scoring;

namespace CQC.Game.AI.Utility.Nodes
{
    /// <summary>
    /// A value node as wired into a utility: the provider's raw value goes through the curve to become a 0..1 score.
    /// The curve's X axis is the raw value (so a speed curve can run 0..40) and its Y axis is the score. Without a
    /// curve the raw value is the score. Any <see cref="IResponseCurve"/> works.
    /// </summary>
    [Serializable]
    public sealed class UtilityInput
    {
        [SerializeReference] private IUtilityValueProvider provider;
        [SerializeReference] private IResponseCurve curve = ResponseCurves.Default();
        [SerializeField, HideInInspector] private Hash128 nodeId;

        public UtilityInput() { }

        /// <param name="curve">Null for no curve: the raw value is the score.</param>
        public UtilityInput(IUtilityValueProvider provider, IResponseCurve curve = null)
        {
            this.provider = provider;
            this.curve = curve;
        }

        public IUtilityValueProvider Provider => provider;
        /// <summary>The response curve, or null when the value is used directly.</summary>
        public IResponseCurve Curve => curve;
        public bool HasCurve => curve != null;
        public string Label => provider != null ? provider.GetType().Name : "(none)";

        /// <summary>Graph node this input was compiled from; set by the importer.</summary>
        public Hash128 NodeId { get => nodeId; set => nodeId = value; }

        /// <summary>Inputs inside operations below this one, counted depth first.</summary>
        public int NestedCount => provider is ScoreOperation operation ? operation.NestedCount : 0;

        public float Evaluate(IUtilityBrain brain, ref InputTrace trace)
        {
            int nested = 0;
            return Evaluate(brain, ref trace, null, ref nested);
        }

        /// <summary>As above; an operation also records its own inputs into <paramref name="owner"/>'s nested traces.</summary>
        public float Evaluate(IUtilityBrain brain, ref InputTrace trace, UtilityScoreTrace owner, ref int nested)
        {
            float raw = provider is ScoreOperation operation ? operation.Evaluate(brain, owner, ref nested)
                : provider != null ? provider.GetValue(brain) : 0f;
            float unclamped = HasCurve ? curve.Evaluate(raw) : raw;
            ScoreRange.Assert(unclamped, Label, HasCurve ? "curve output" : "value (no curve)");
            float score = Mathf.Clamp01(unclamped);
            trace.Raw = raw;
            trace.Score = score;
            return score;
        }
    }
}
