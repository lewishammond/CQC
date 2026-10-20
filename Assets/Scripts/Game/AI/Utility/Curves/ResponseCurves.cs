using System;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>Base for curve shapes: clamps x to 0..1, applies <see cref="Shape"/>, optional invert, clamps the result.</summary>
    [Serializable]
    public abstract class ResponseCurve : IResponseCurve
    {
        [Tooltip("Flip the output (1 - y): high input gives a low score.")]
        [SerializeField] private bool invert;

        public bool Invert
        {
            get => invert;
            set => invert = value;
        }

        public float Evaluate(float x)
        {
            float y = Shape(Mathf.Clamp01(x));
            if (float.IsNaN(y))
                y = 0f;
            return Mathf.Clamp01(invert ? 1f - y : y);
        }

        protected abstract float Shape(float x);
    }

    /// <summary>y = slope * x + offset.</summary>
    [Serializable, UtilityResponseCurve("Linear")]
    public sealed class LinearCurve : ResponseCurve
    {
        [SerializeField] private float slope = 1f;
        [SerializeField] private float offset;

        public LinearCurve() { }

        public LinearCurve(float slope, float offset = 0f)
        {
            this.slope = slope;
            this.offset = offset;
        }

        protected override float Shape(float x) => slope * x + offset;
    }

    /// <summary>y = x^exponent. Above 1 stays low then rises; below 1 rises fast then flattens.</summary>
    [Serializable, UtilityResponseCurve("Polynomial")]
    public sealed class PolynomialCurve : ResponseCurve
    {
        [SerializeField, Min(0f)] private float exponent = 2f;

        public PolynomialCurve() { }
        public PolynomialCurve(float exponent) => this.exponent = exponent;

        protected override float Shape(float x) => Mathf.Pow(x, exponent);
    }

    /// <summary>S-curve: y = 1 / (1 + e^(-steepness * (x - midpoint))).</summary>
    [Serializable, UtilityResponseCurve("Logistic (S-curve)")]
    public sealed class LogisticCurve : ResponseCurve
    {
        [SerializeField] private float steepness = 10f;
        [SerializeField, Range(0f, 1f)] private float midpoint = 0.5f;

        public LogisticCurve() { }

        public LogisticCurve(float steepness, float midpoint)
        {
            this.steepness = steepness;
            this.midpoint = midpoint;
        }

        protected override float Shape(float x) => 1f / (1f + Mathf.Exp(-steepness * (x - midpoint)));
    }

    /// <summary>Inverse S-curve: steep at both ends, flat in the middle.</summary>
    [Serializable, UtilityResponseCurve("Logit")]
    public sealed class LogitCurve : ResponseCurve
    {
        [Tooltip("Higher values flatten the middle section.")]
        [SerializeField, Min(0.01f)] private float spread = 5f;

        protected override float Shape(float x)
        {
            float clamped = Mathf.Clamp(x, 0.0001f, 0.9999f);
            return Mathf.Log(clamped / (1f - clamped)) / (2f * spread) + 0.5f;
        }
    }

    /// <summary>Smooth ease in/out: y = (1 - cos(pi * x)) / 2.</summary>
    [Serializable, UtilityResponseCurve("Sine (ease in-out)")]
    public sealed class SineCurve : ResponseCurve
    {
        protected override float Shape(float x) => (1f - Mathf.Cos(Mathf.PI * x)) * 0.5f;
    }

    /// <summary>0 below the threshold, 1 at or above it.</summary>
    [Serializable, UtilityResponseCurve("Step")]
    public sealed class StepCurve : ResponseCurve
    {
        [SerializeField, Range(0f, 1f)] private float threshold = 0.5f;

        public StepCurve() { }
        public StepCurve(float threshold) => this.threshold = threshold;

        protected override float Shape(float x) => x >= threshold ? 1f : 0f;
    }

    /// <summary>Hand-drawn shape. Not Burst-friendly; bake to a lookup table if scoring is ever jobified.</summary>
    [Serializable, UtilityResponseCurve("Custom (AnimationCurve)")]
    public sealed class CustomCurve : ResponseCurve
    {
        [SerializeField] private AnimationCurve curve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        public CustomCurve() { }
        public CustomCurve(AnimationCurve curve) => this.curve = curve;

        protected override float Shape(float x) => curve != null ? curve.Evaluate(x) : x;
    }
}
