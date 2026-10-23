using System;
using UnityEngine;

namespace CQC.Game.AI.Utility.Curves
{
    /// <summary>
    /// A response curve to put on any component or asset: <c>public ResponseCurve falloff = new(0f, 50f);</c> then
    /// <c>falloff.Evaluate(distance)</c>. The inspector shows it as a chart; click it to edit it with the same editor
    /// as Utility AI Value nodes (shapes or custom points). Add <see cref="ResponseCurveAxisAttribute"/> to the field
    /// to name the X axis and its unit.
    /// </summary>
    [Serializable]
    public sealed class ResponseCurve : IResponseCurve
    {
        // Null (e.g. data saved before the field had an initializer) means a straight line over 0..1.
        [SerializeReference] private IResponseCurve curve;

        /// <summary>A rising straight line over 0..1.</summary>
        public ResponseCurve() : this(0f, 1f) { }

        /// <summary>A rising straight line over <paramref name="from"/>..<paramref name="to"/>, ready to reshape.</summary>
        public ResponseCurve(float from, float to) => curve = ResponseCurves.Default(from, to);

        public ResponseCurve(IResponseCurve curve) => this.curve = curve;

        /// <summary>The curve inside: a <see cref="ShapedResponseCurve"/>, <see cref="PointsResponseCurve"/> or your own.</summary>
        public IResponseCurve Curve
        {
            get => curve;
            set => curve = value;
        }

        public float Start => curve?.Start ?? 0f;
        public float End => curve?.End ?? 1f;
        public bool IsConstant => curve != null && curve.IsConstant;

        // No curve yet: the default straight line 0→0, 1→1.
        public float Evaluate(float raw) => curve?.Evaluate(raw) ?? Mathf.Clamp01(raw);

        public string Describe(string unit = null) => curve != null ? curve.Describe(unit) : $"{ResponseCurves.Range(0f, 1f, unit)} · Linear, rising";

        public IResponseCurve Clone() => new ResponseCurve(curve?.Clone());
    }

    /// <summary>Labels a <see cref="ResponseCurve"/> field's X axis, e.g. <c>[ResponseCurveAxis("Distance", "m")]</c>.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ResponseCurveAxisAttribute : PropertyAttribute
    {
        public ResponseCurveAxisAttribute(string label, string unit = null)
        {
            Label = label;
            Unit = unit;
        }

        /// <summary>What the X axis measures, e.g. "Distance".</summary>
        public string Label { get; }

        /// <summary>Unit of the X axis, e.g. "m"; may be null.</summary>
        public string Unit { get; }
    }
}
