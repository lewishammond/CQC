using System;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    public enum UtilityInputMode
    {
        /// <summary>Use the provider's value as is (optionally clamped to 0..1).</summary>
        Raw,
        /// <summary>Remap [min, max] to 0..1.</summary>
        Normalised,
        /// <summary>Remap [min, max] to 0..1, then apply a response curve.</summary>
        Curve,
    }

    /// <summary>One weighted input on a utility: provider value, then optional normalisation and response curve.</summary>
    [Serializable]
    public sealed class UtilityInput
    {
        [SerializeReference] private IUtilityValueProvider provider;
        [SerializeField] private UtilityInputMode mode = UtilityInputMode.Normalised;
        [SerializeField] private float min;
        [SerializeField] private float max = 1f;
        [SerializeReference] private IResponseCurve curve;
        [Tooltip("Clamp the result to 0..1. Turn off only for pure values fed to math nodes.")]
        [SerializeField] private bool clamp01 = true;
        [Tooltip("Importance of this input to the combiner. 0 ignores it.")]
        [SerializeField, Min(0f)] private float weight = 1f;

        public UtilityInput() { }

        public UtilityInput(IUtilityValueProvider provider, UtilityInputMode mode, float min = 0f, float max = 1f,
            IResponseCurve curve = null, float weight = 1f, bool clamp01 = true)
        {
            this.provider = provider;
            this.mode = mode;
            this.min = min;
            this.max = max;
            this.curve = curve;
            this.weight = weight;
            this.clamp01 = clamp01;
        }

        public IUtilityValueProvider Provider => provider;
        public UtilityInputMode Mode => mode;
        public float Min => min;
        public float Max => max;
        public IResponseCurve Curve => curve;
        public bool Clamp01 => clamp01;
        public float Weight => weight;

        /// <summary>Display label: the provider's type name.</summary>
        public string Label => provider != null ? provider.GetType().Name : "(none)";

        public float Evaluate(IUtilityBrain brain, ref InputTrace trace)
        {
            float raw = provider != null ? provider.GetValue(brain) : 0f;
            float normalised = mode == UtilityInputMode.Raw ? raw : Normalise(raw);
            float score = mode == UtilityInputMode.Curve && curve != null ? curve.Evaluate(normalised) : normalised;
            if (clamp01)
                score = Mathf.Clamp01(score);

            trace.Raw = raw;
            trace.Normalised = normalised;
            trace.Score = score;
            trace.Weight = weight;
            return score;
        }

        private float Normalise(float raw)
        {
            float range = max - min;
            return Mathf.Approximately(range, 0f) ? (raw >= max ? 1f : 0f) : (raw - min) / range;
        }
    }

    /// <summary>A precondition plus an optional negation.</summary>
    [Serializable]
    public sealed class UtilityPreconditionEntry
    {
        [SerializeReference] private IPrecondition condition;
        [Tooltip("Pass when the condition is NOT met.")]
        [SerializeField] private bool negate;

        public UtilityPreconditionEntry() { }

        public UtilityPreconditionEntry(IPrecondition condition, bool negate = false)
        {
            this.condition = condition;
            this.negate = negate;
        }

        public IPrecondition Condition => condition;
        public bool Negate => negate;

        /// <summary>A missing condition fails, so a half-authored node never silently passes.</summary>
        public bool IsMet(IUtilityBrain brain) => condition != null && condition.IsMet(brain) != negate;
    }
}
