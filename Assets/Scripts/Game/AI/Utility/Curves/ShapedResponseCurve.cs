using System;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace CQC.Game.AI.Utility.Curves
{
    /// <summary>The named shapes a <see cref="ShapedResponseCurve"/> can take.</summary>
    public enum ResponseShape
    {
        /// <summary>Straight line.</summary>
        Linear,
        /// <summary>Eases in and out: flat at both ends.</summary>
        Smooth,
        /// <summary>Stays low, rises quickly around Midpoint, then stays high.</summary>
        SCurve,
        /// <summary>Highest at Midpoint, falling off both sides.</summary>
        Bell,
        /// <summary>Slow start, fast finish.</summary>
        Exponential,
        /// <summary>Fast start, slow finish.</summary>
        Logarithmic,
        /// <summary>Low until Midpoint, then high.</summary>
        Step,
    }

    /// <summary>
    /// A curve picked by name and tuned with a few sliders. The raw value is placed along From..To, shaped, optionally
    /// flipped, then scaled to Low..High. Raw values outside From..To score as the nearest end.
    /// </summary>
    [Serializable]
    [MovedFrom(false, sourceNamespace: "CQC.Game.AI.Utility", sourceAssembly: "CQC.Game.AI.Utility")]
    public sealed class ShapedResponseCurve : IResponseCurve
    {
        [SerializeField] private ResponseShape shape;
        [SerializeField] private float from;
        [SerializeField] private float to = 1f;
        [SerializeField] private float steepness = 1f;
        [SerializeField] private float midpoint = 0.5f;
        [SerializeField] private bool flip;
        [SerializeField] private float low;
        [SerializeField] private float high = 1f;

        public ShapedResponseCurve() { }

        public ShapedResponseCurve(ResponseShape shape, float from, float to, bool flip = false)
        {
            this.shape = shape;
            this.from = from;
            this.to = to;
            this.flip = flip;
        }

        public ResponseShape Shape { get => shape; set => shape = value; }
        /// <summary>Raw value where the shape starts.</summary>
        public float From { get => from; set => from = value; }
        /// <summary>Raw value where the shape ends.</summary>
        public float To { get => to; set => to = value; }
        /// <summary>How sharp the bend is (S-Curve, Bell, Exponential, Logarithmic). 1 is a moderate bend.</summary>
        public float Steepness { get => steepness; set => steepness = Mathf.Max(0.05f, value); }
        /// <summary>Where along From..To (0..1) the S-Curve rises, the Bell peaks or the Step switches.</summary>
        public float Midpoint { get => midpoint; set => midpoint = Mathf.Clamp01(value); }
        /// <summary>Mirror top to bottom: rising becomes falling, a peak becomes a dip.</summary>
        public bool Flip { get => flip; set => flip = value; }
        /// <summary>Score at the bottom of the shape.</summary>
        public float Low { get => low; set => low = value; }
        /// <summary>Score at the top of the shape.</summary>
        public float High { get => high; set => high = value; }

        public float Start => from;
        public float End => to;
        public bool IsConstant => Mathf.Approximately(low, high);

        public static bool UsesSteepness(ResponseShape shape) =>
            shape == ResponseShape.SCurve || shape == ResponseShape.Bell || shape == ResponseShape.Exponential ||
            shape == ResponseShape.Logarithmic;

        public static bool UsesMidpoint(ResponseShape shape) =>
            shape == ResponseShape.SCurve || shape == ResponseShape.Bell || shape == ResponseShape.Step;

        public float Evaluate(float raw)
        {
            float t = to > from ? Mathf.Clamp01((raw - from) / (to - from)) : raw >= from ? 1f : 0f;
            float y = Shaped(t);
            if (flip)
                y = 1f - y;
            return low + (high - low) * y;
        }

        /// <summary>The shape on 0..1 in and out, before Flip and Low/High.</summary>
        private float Shaped(float t)
        {
            float k = Mathf.Max(0.05f, steepness);
            switch (shape)
            {
                case ResponseShape.Smooth:
                    return t * t * (3f - 2f * t);
                case ResponseShape.SCurve:
                {
                    // Logistic, rescaled so it still runs exactly 0..1 across the range.
                    float sharpness = 10f * k;
                    float start = Logistic(0f, sharpness);
                    float end = Logistic(1f, sharpness);
                    return end > start ? (Logistic(t, sharpness) - start) / (end - start) : t;
                }
                case ResponseShape.Bell:
                {
                    float width = 0.2f / k;
                    float d = t - midpoint;
                    return Mathf.Exp(-(d * d) / (2f * width * width));
                }
                case ResponseShape.Exponential:
                    return Mathf.Pow(t, 1f + k);
                case ResponseShape.Logarithmic:
                    return 1f - Mathf.Pow(1f - t, 1f + k);
                case ResponseShape.Step:
                    return t >= midpoint ? 1f : 0f;
                default:
                    return t;
            }
        }

        private float Logistic(float t, float sharpness) => 1f / (1f + Mathf.Exp(-sharpness * (t - midpoint)));

        public string Describe(string unit = null)
        {
            string range = ResponseCurves.Range(from, to, unit);
            if (IsConstant)
                return $"{range} · flat";
            bool rises = (high > low) != flip;
            string at = ResponseCurves.Number(Mathf.Lerp(from, to, midpoint));
            switch (shape)
            {
                case ResponseShape.Bell:
                    return $"{range} · {(rises ? "peak" : "dip")} at {at}";
                case ResponseShape.Step:
                    return $"{range} · step {(rises ? "up" : "down")} at {at}";
                default:
                    return $"{range} · {Name(shape)}, {(rises ? "rising" : "falling")}";
            }
        }

        /// <summary>
        /// The same curve as custom points: enough points, with matching slopes, to trace it closely (a Step becomes an
        /// exact corner).
        /// </summary>
        public PointsResponseCurve ToPoints()
        {
            if (shape != ResponseShape.Step || to <= from)
                return PointsResponseCurve.Sample(this, shape == ResponseShape.Linear || IsConstant ? 2 : 13);

            float at = Mathf.Lerp(from, to, midpoint);
            float before = Evaluate(from), after = Evaluate(to);
            float edge = Mathf.Max((to - from) * 1e-4f, 1e-5f);
            var keys = new System.Collections.Generic.List<Keyframe> { new(from, before, 0f, 0f) };
            if (at - edge > from)
                keys.Add(new Keyframe(at - edge, before, 0f, 0f));
            keys.Add(new Keyframe(at, after, 0f, 0f));
            if (at < to)
                keys.Add(new Keyframe(to, after, 0f, 0f));
            return new PointsResponseCurve(keys.ToArray());
        }

        public static string Name(ResponseShape shape) => shape switch
        {
            ResponseShape.SCurve => "S-curve",
            _ => shape.ToString(),
        };

        public IResponseCurve Clone() => (ShapedResponseCurve)MemberwiseClone();
    }
}
