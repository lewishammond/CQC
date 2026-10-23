using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace CQC.Game.AI.Utility.Curves
{
    /// <summary>A curve through points you place yourself (a Unity <see cref="AnimationCurve"/>).</summary>
    [Serializable]
    [MovedFrom(false, sourceNamespace: "CQC.Game.AI.Utility", sourceAssembly: "CQC.Game.AI.Utility")]
    public sealed class PointsResponseCurve : IResponseCurve
    {
        [SerializeField] private AnimationCurve points = new();

        public PointsResponseCurve() { }

        public PointsResponseCurve(params Keyframe[] keys) => points = new AnimationCurve(keys);

        /// <summary>A straight line from (x0, y0) to (x1, y1).</summary>
        public static PointsResponseCurve Linear(float x0, float y0, float x1, float y1) =>
            new(AnimationCurve.Linear(x0, y0, x1, y1).keys);

        /// <summary>The points; edit them in place.</summary>
        public AnimationCurve Points => points;

        public float Start => points.length > 0 ? points[0].time : 0f;
        public float End => points.length > 0 ? points[points.length - 1].time : 1f;
        public bool IsConstant => points.length == 1;

        // No points: the raw value is the score.
        public float Evaluate(float raw) => points.length > 0 ? points.Evaluate(raw) : raw;

        public string Describe(string unit = null) => points.length > 0 ? ResponseCurves.DescribeShape(this, unit) : "as is";

        /// <summary>
        /// Points that trace <paramref name="curve"/> over its range, as a starting point for editing by hand (e.g. when
        /// switching a shaped curve to custom points).
        /// </summary>
        public static PointsResponseCurve Sample(IResponseCurve curve, int count = 5)
        {
            count = Mathf.Max(2, count);
            float start = curve.Start;
            float end = curve.End > start ? curve.End : start + 1f;
            // Slopes measured just inside each side of the point, so corners (like a Step) stay sharp.
            float h = (end - start) * 1e-3f;
            var keys = new Keyframe[count];
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(start, end, i / (count - 1f));
                float y = curve.Evaluate(x);
                float inSlope = i > 0 ? (y - curve.Evaluate(x - h)) / h : 0f;
                float outSlope = i < count - 1 ? (curve.Evaluate(x + h) - y) / h : 0f;
                keys[i] = new Keyframe(x, y, inSlope, outSlope);
            }
            return new PointsResponseCurve(keys);
        }

        public IResponseCurve Clone() => new PointsResponseCurve(points.keys);
    }
}
