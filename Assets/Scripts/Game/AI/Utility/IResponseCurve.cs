using System.Globalization;
using UnityEngine;

namespace CQC.Game.AI.Utility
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

        /// <summary>Short summary for the node header, e.g. "0–50 · falling".</summary>
        string Describe();

        /// <summary>An independent copy: compiled graphs never share a curve with the node they came from.</summary>
        IResponseCurve Clone();
    }

    /// <summary>Helpers that work on any <see cref="IResponseCurve"/> by sampling <see cref="IResponseCurve.Evaluate"/>.</summary>
    public static class ResponseCurves
    {
        /// <summary>The curve a new Value node starts with: a straight line 0→0, 1→1, so 0..1 values pass through.</summary>
        public static IResponseCurve Default() => PointsResponseCurve.Linear(0f, 0f, 1f, 1f);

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
        public static string DescribeShape(IResponseCurve curve)
        {
            float start = curve.Start;
            float end = curve.End;
            string range = $"{Number(start)}–{Number(end)}";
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

        public static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
