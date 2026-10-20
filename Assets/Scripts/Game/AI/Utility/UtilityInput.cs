using System;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// A value node as wired into a utility: the provider's raw value goes through the curve to become a 0..1 score.
    /// The curve's X axis is the raw value (so a speed curve can run 0..40) and its Y axis is the score. Without a
    /// curve the raw value is the score.
    /// </summary>
    [Serializable]
    public sealed class UtilityInput
    {
        [SerializeReference] private IUtilityValueProvider provider;
        [SerializeField] private AnimationCurve curve = DefaultCurve();
        [SerializeField, HideInInspector] private Hash128 nodeId;

        public UtilityInput() { }

        /// <param name="curve">Null for no curve: the raw value is the score.</param>
        public UtilityInput(IUtilityValueProvider provider, AnimationCurve curve = null)
        {
            this.provider = provider;
            this.curve = curve;
        }

        public IUtilityValueProvider Provider => provider;
        /// <summary>The response curve, or null/empty when the value is used directly.</summary>
        public AnimationCurve Curve => curve;
        public bool HasCurve => curve != null && curve.length > 0;
        public string Label => provider != null ? provider.GetType().Name : "(none)";

        /// <summary>Graph node this input was compiled from; set by the importer.</summary>
        public Hash128 NodeId { get => nodeId; set => nodeId = value; }

        /// <summary>Straight line 0→0, 1→1: values already in 0..1 pass through unchanged.</summary>
        public static AnimationCurve DefaultCurve() => AnimationCurve.Linear(0f, 0f, 1f, 1f);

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
