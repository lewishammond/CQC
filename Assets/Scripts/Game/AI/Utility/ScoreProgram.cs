using System;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    public enum ScoreOpCode : byte
    {
        /// <summary>Push P0.</summary>
        Constant,
        /// <summary>Push the score of utility Index.</summary>
        Utility,
        /// <summary>x → 1 - x.</summary>
        Invert,
        /// <summary>x → -x.</summary>
        Negate,
        Add,
        Subtract,
        Multiply,
        /// <summary>a / b; 0 when b is 0.</summary>
        Divide,
        Min,
        Max,
        /// <summary>a^b.</summary>
        Power,
        Clamp01,
        /// <summary>Remap [P0, P1] to [P2, P3] (unclamped).</summary>
        Remap,
        /// <summary>Apply curve Index to x.</summary>
        Curve,
    }

    /// <summary>One postfix instruction. Unmanaged so a scoring job could consume it later.</summary>
    [Serializable]
    public struct ScoreOp
    {
        public ScoreOpCode Code;
        public int Index;
        public float P0;
        public float P1;
        public float P2;
        public float P3;

        public static ScoreOp Constant(float value) => new ScoreOp { Code = ScoreOpCode.Constant, P0 = value };
        public static ScoreOp Utility(int index) => new ScoreOp { Code = ScoreOpCode.Utility, Index = index };
        public static ScoreOp Op(ScoreOpCode code) => new ScoreOp { Code = code };
        public static ScoreOp Curve(int curveIndex) => new ScoreOp { Code = ScoreOpCode.Curve, Index = curveIndex };

        public static ScoreOp Remap(float fromMin, float fromMax, float toMin, float toMax) =>
            new ScoreOp { Code = ScoreOpCode.Remap, P0 = fromMin, P1 = fromMax, P2 = toMin, P3 = toMax };
    }

    /// <summary>Supplies utility scores to a <see cref="ScoreProgram"/>, scoring lazily if needed.</summary>
    public interface IUtilityScoreSource
    {
        float GetUtilityScore(int utilityIndex);
    }

    /// <summary>
    /// A compiled chain of math nodes between a Utility and a Brain, in postfix order. An empty program means "the
    /// primary utility's score unchanged". Evaluated on a fixed stack with no allocations.
    /// </summary>
    [Serializable]
    public sealed class ScoreProgram
    {
        public const int MaxStack = 16;

        [SerializeField] private ScoreOp[] ops = Array.Empty<ScoreOp>();
        [SerializeReference] private IResponseCurve[] curves = Array.Empty<IResponseCurve>();

        public ScoreProgram() { }

        public ScoreProgram(ScoreOp[] ops, IResponseCurve[] curves = null)
        {
            this.ops = ops ?? Array.Empty<ScoreOp>();
            this.curves = curves ?? Array.Empty<IResponseCurve>();
        }

        public bool IsEmpty => ops == null || ops.Length == 0;
        public ReadOnlySpan<ScoreOp> Ops => ops;
        public ReadOnlySpan<IResponseCurve> Curves => curves;

        /// <summary>Runs the program. Malformed programs (stack under/overflow) return 0 rather than throw.</summary>
        public float Evaluate(IUtilityScoreSource source)
        {
            Span<float> stack = stackalloc float[MaxStack];
            int top = 0;

            foreach (ScoreOp op in ops)
            {
                switch (op.Code)
                {
                    case ScoreOpCode.Constant:
                    case ScoreOpCode.Utility:
                        if (top >= MaxStack)
                            return 0f;
                        stack[top++] = op.Code == ScoreOpCode.Constant ? op.P0 : source.GetUtilityScore(op.Index);
                        break;

                    case ScoreOpCode.Invert:
                    case ScoreOpCode.Negate:
                    case ScoreOpCode.Clamp01:
                    case ScoreOpCode.Remap:
                    case ScoreOpCode.Curve:
                        if (top < 1)
                            return 0f;
                        stack[top - 1] = Unary(op, stack[top - 1]);
                        break;

                    default:
                        if (top < 2)
                            return 0f;
                        float b = stack[--top];
                        stack[top - 1] = Binary(op.Code, stack[top - 1], b);
                        break;
                }
            }

            return top == 1 ? stack[0] : 0f;
        }

        private float Unary(in ScoreOp op, float x)
        {
            switch (op.Code)
            {
                case ScoreOpCode.Invert: return 1f - x;
                case ScoreOpCode.Negate: return -x;
                case ScoreOpCode.Clamp01: return Mathf.Clamp01(x);
                case ScoreOpCode.Remap:
                    float range = op.P1 - op.P0;
                    float t = Mathf.Approximately(range, 0f) ? 0f : (x - op.P0) / range;
                    return op.P2 + (op.P3 - op.P2) * t;
                case ScoreOpCode.Curve:
                    IResponseCurve curve = op.Index >= 0 && op.Index < curves.Length ? curves[op.Index] : null;
                    return curve != null ? curve.Evaluate(x) : x;
                default: return x;
            }
        }

        private static float Binary(ScoreOpCode code, float a, float b)
        {
            switch (code)
            {
                case ScoreOpCode.Add: return a + b;
                case ScoreOpCode.Subtract: return a - b;
                case ScoreOpCode.Multiply: return a * b;
                case ScoreOpCode.Divide: return b == 0f ? 0f : a / b;
                case ScoreOpCode.Min: return Mathf.Min(a, b);
                case ScoreOpCode.Max: return Mathf.Max(a, b);
                case ScoreOpCode.Power: return a < 0f ? 0f : Mathf.Pow(a, b);
                default: return a;
            }
        }
    }
}
