using System;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>A curve through points you place yourself (a Unity <see cref="AnimationCurve"/>).</summary>
    [Serializable]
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
            var keys = new Keyframe[count];
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(curve.Start, curve.End, i / (count - 1f));
                keys[i] = new Keyframe(x, curve.Evaluate(x));
            }
            var result = new PointsResponseCurve(keys);
            for (int i = 0; i < count; i++)
                result.points.SmoothTangents(i, 0f);
            return result;
        }

        public IResponseCurve Clone() => new PointsResponseCurve(points.keys);
    }
}
