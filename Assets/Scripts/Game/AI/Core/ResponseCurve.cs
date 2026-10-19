using System;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>The shape of a <see cref="ResponseCurve"/>.</summary>
    public enum ResponseCurveType
    {
        /// <summary>Straight line: <c>Slope·(x − XShift) + YShift</c>.</summary>
        Linear,
        /// <summary>Power curve: <c>Slope·(x − XShift)^Exponent + YShift</c>. Exponent 2 = slow start, 0.5 = fast start.</summary>
        Polynomial,
        /// <summary>S-curve: <c>Exponent / (1 + e^(−Slope·(x − XShift))) + YShift</c>. A soft switch around XShift.</summary>
        Logistic,
        /// <summary>Inverse S-curve: flat in the middle, steep at both ends, centred on XShift.</summary>
        Logit,
        /// <summary>Sine wave: <c>Slope·sin(π·Exponent·(x − XShift)) + YShift</c>. Exponent 1 = a hump peaking at 0.5.</summary>
        Sine,
        /// <summary>Hard switch: <c>YShift</c> below XShift, <c>Slope + YShift</c> from XShift up.</summary>
        Step,
        /// <summary>Bell: <c>Slope·e^(−Exponent·(x − XShift)²) + YShift</c>. Peaks at XShift; Exponent sets how narrow.</summary>
        Bell,
        /// <summary>A hand-drawn <see cref="AnimationCurve"/>, baked into samples.</summary>
        Custom,
    }

    /// <summary>
    /// Turns a 0..1 input into a 0..1 score. Designers pick a <see cref="ResponseCurveType"/> and tune four numbers; the
    /// result is always clamped to 0..1 (and NaN becomes 0), so a curve can never break a decision.
    /// </summary>
    [Serializable]
    public struct ResponseCurve
    {
        /// <summary>Samples a Custom curve is baked into.</summary>
        public const int CustomSampleCount = 64;

        [Tooltip("The shape of the curve.")]
        public ResponseCurveType Type;
        [Tooltip("m — how steep the curve is (or its height for Sine, Step and Bell). Negative flips it.")]
        public float Slope;
        [Tooltip("k — the curve's power (Polynomial), height (Logistic), sharpness (Logit, Bell) or frequency (Sine).")]
        public float Exponent;
        [Tooltip("c — moves the curve left/right: the input where the interesting part happens.")]
        public float XShift;
        [Tooltip("b — moves the curve up/down.")]
        public float YShift;
        [Tooltip("Flip the result: 1 − score.")]
        public bool Invert;
        /// <summary>Where a Custom curve's samples start in the brain's sample table.</summary>
        [HideInInspector] public int SampleOffset;

        public static ResponseCurve Linear => new() { Type = ResponseCurveType.Linear, Slope = 1f, Exponent = 1f };
        public static ResponseCurve Quadratic => new() { Type = ResponseCurveType.Polynomial, Slope = 1f, Exponent = 2f };
        public static ResponseCurve Logistic => new() { Type = ResponseCurveType.Logistic, Slope = 10f, Exponent = 1f, XShift = 0.5f };
        public static ResponseCurve Logit => new() { Type = ResponseCurveType.Logit, Slope = 1f, Exponent = 5f, XShift = 0.5f };
        public static ResponseCurve Sine => new() { Type = ResponseCurveType.Sine, Slope = 1f, Exponent = 1f };
        public static ResponseCurve Step => new() { Type = ResponseCurveType.Step, Slope = 1f, XShift = 0.5f };
        public static ResponseCurve Bell => new() { Type = ResponseCurveType.Bell, Slope = 1f, Exponent = 20f, XShift = 0.5f };

        /// <summary>Default numbers for a freshly picked <paramref name="type"/>.</summary>
        public static ResponseCurve Preset(ResponseCurveType type) => type switch {
            ResponseCurveType.Linear => Linear,
            ResponseCurveType.Polynomial => Quadratic,
            ResponseCurveType.Logistic => Logistic,
            ResponseCurveType.Logit => Logit,
            ResponseCurveType.Sine => Sine,
            ResponseCurveType.Step => Step,
            ResponseCurveType.Bell => Bell,
            _ => new ResponseCurve { Type = type, Slope = 1f, Exponent = 1f },
        };

        /// <summary>Scores <paramref name="x"/>. <paramref name="samples"/> is only read by Custom curves.</summary>
        public readonly float Evaluate(float x, float[] samples = null)
        {
            x = Saturate(x);
            float d = x - XShift;
            float y;
            switch (Type) {
                case ResponseCurveType.Linear:
                    y = Slope * d + YShift;
                    break;
                case ResponseCurveType.Polynomial:
                    y = Slope * SignedPow(d, Exponent) + YShift;
                    break;
                case ResponseCurveType.Logistic:
                    y = Exponent / (1f + MathF.Exp(-Slope * d)) + YShift;
                    break;
                case ResponseCurveType.Logit: {
                    const float epsilon = 0.0001f;
                    float z = Mathf.Clamp(d + 0.5f, epsilon, 1f - epsilon);
                    float sharpness = Mathf.Max(0.0001f, Exponent);
                    y = Slope * MathF.Log(z / (1f - z)) / sharpness + 0.5f + YShift;
                    break;
                }
                case ResponseCurveType.Sine:
                    y = Slope * MathF.Sin(MathF.PI * Exponent * d) + YShift;
                    break;
                case ResponseCurveType.Step:
                    y = (d >= 0f ? Slope : 0f) + YShift;
                    break;
                case ResponseCurveType.Bell:
                    y = Slope * MathF.Exp(-Exponent * d * d) + YShift;
                    break;
                case ResponseCurveType.Custom:
                    y = SampleCustom(x, samples, SampleOffset);
                    break;
                default:
                    y = 0f;
                    break;
            }

            y = Saturate(y);
            return Invert ? 1f - y : y;
        }

        /// <summary>Bakes <paramref name="curve"/> over 0..1 into <see cref="CustomSampleCount"/> samples.</summary>
        public static void Bake(AnimationCurve curve, float[] destination, int offset)
        {
            for (int i = 0; i < CustomSampleCount; i++) {
                float x = i / (float)(CustomSampleCount - 1);
                destination[offset + i] = curve != null ? curve.Evaluate(x) : 0f;
            }
        }

        private static float SampleCustom(float x, float[] samples, int offset)
        {
            if (samples == null || offset < 0 || offset + CustomSampleCount > samples.Length)
                return 0f;
            float position = x * (CustomSampleCount - 1);
            int index = Math.Min((int)position, CustomSampleCount - 2);
            float t = position - index;
            return samples[offset + index] + (samples[offset + index + 1] - samples[offset + index]) * t;
        }

        private static float SignedPow(float value, float exponent)
        {
            if (value >= 0f)
                return MathF.Pow(value, exponent);
            // Negative bases with fractional powers have no real result; mirror them so the curve stays continuous.
            float magnitude = MathF.Pow(-value, exponent);
            return MathF.Abs(exponent % 2f - 1f) < 0.0001f ? -magnitude : magnitude;
        }

        /// <summary>Clamps to 0..1, mapping NaN to 0.</summary>
        public static float Saturate(float value)
        {
            if (float.IsNaN(value))
                return 0f;
            return value < 0f ? 0f : value > 1f ? 1f : value;
        }
    }
}
