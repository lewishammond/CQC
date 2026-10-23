using System.Globalization;
using UnityEngine;

namespace CQC.Game.AI.Utility.Curves
{
    /// <summary>
    /// Turns a Value's raw reading (X, e.g. speed in m/s) into a score (Y, 0..1). Everything that scores, checks or
    /// shows a curve goes through this interface, so new kinds of curve drop in without touching the callers.
    /// </summary>
    public interface IResponseCurve
    {
        /// <summary>The score for <paramref name="raw"/>. Called every tick: must not allocate.</summary>
        float Evaluate(float raw);

        /// <summary>First X the curve is shaped over (raw units).</summary>
        float Start { get; }

        /// <summary>Last X the curve is shaped over (raw units).</summary>
        float End { get; }

        /// <summary>True when every value gets the same score, e.g. a single point.</summary>
        bool IsConstant { get; }

        /// <summary>Short summary for the node header, e.g. "0–50 m · falling". <paramref name="unit"/> follows the range.</summary>
        string Describe(string unit = null);

        /// <summary>An independent copy: compiled graphs never share a curve with the node they came from.</summary>
        IResponseCurve Clone();
    }

    /// <summary>Helpers that work on any <see cref="IResponseCurve"/> by sampling <see cref="IResponseCurve.Evaluate"/>.</summary>
    public static class ResponseCurves
    {
        /// <summary>The curve a new Value node starts with: a rising line over <paramref name="from"/>..<paramref name="to"/>.</summary>
        public static IResponseCurve Default(float from = 0f, float to = 1f) => new ShapedResponseCurve(ResponseShape.Linear, from, to);

        /// <summary>Samples across the curve's range, so overshoot between points is caught too.</summary>
        public static bool StaysInScoreRange(IResponseCurve curve)
        {
            const int Samples = 64;
            for (int i = 0; i <= Samples; i++)
            {
                float value = curve.Evaluate(Mathf.Lerp(curve.Start, curve.End, i / (float)Samples));
                if (value < -0.001f || value > 1.001f)
                    return false;
            }
            return true;
        }

        /// <summary>The curve's X range and shape: rising, falling, peak at X, dip at X or flat.</summary>
        public static string DescribeShape(IResponseCurve curve, string unit = null)
        {
            float start = curve.Start;
            float end = curve.End;
            string range = Range(start, end, unit);
            if (curve.IsConstant || end <= start)
                return $"{range} · flat";

            const int Samples = 32;
            const float Tolerance = 0.05f;
            float first = curve.Evaluate(start);
            float last = curve.Evaluate(end);
            float min = first, max = first, minAt = start, maxAt = start;
            for (int i = 1; i <= Samples; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)Samples);
                float y = curve.Evaluate(x);
                if (y > max) { max = y; maxAt = x; }
                if (y < min) { min = y; minAt = x; }
            }

            string shape;
            if (max - min < Tolerance)
                shape = "flat";
            else if (max > first + Tolerance && max > last + Tolerance)
                shape = $"peak at {Number(maxAt)}";
            else if (min < first - Tolerance && min < last - Tolerance)
                shape = $"dip at {Number(minAt)}";
            else
                shape = last > first ? "rising" : "falling";
            return $"{range} · {shape}";
        }

        /// <summary>"0–40" or "0–40 m/s".</summary>
        public static string Range(float start, float end, string unit) =>
            string.IsNullOrEmpty(unit) ? $"{Number(start)}–{Number(end)}" : $"{Number(start)}–{Number(end)} {unit}";

        public static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
