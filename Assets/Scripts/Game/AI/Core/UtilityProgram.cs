using System;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>One step of a compiled value program (postfix: operands are pushed, operators pop them).</summary>
    public enum OpCode : byte
    {
        /// <summary>Push <see cref="Instr.Value"/>.</summary>
        Const,
        /// <summary>Push the value of the brain's input prototype <see cref="Instr.Arg"/>.</summary>
        Input,
        /// <summary>Push graph parameter <see cref="Instr.Arg"/> (blackboard variable, after difficulty overrides).</summary>
        Param,
        /// <summary>Push formula port <see cref="Instr.Arg"/>. Only in formula templates; replaced when compiled into a brain.</summary>
        Slot,
        /// <summary>Pop x, push curve <see cref="Instr.Arg"/>(x).</summary>
        Curve,
        Add, Sub, Mul, Div, Mod, Neg, Not,
        Less, Greater, LessEqual, GreaterEqual, Equal, NotEqual, And, Or,
        Min, Max, Clamp, Clamp01, Abs, Sign, Floor, Ceil, Round, Sqrt, Pow, Exp, Log, Sin, Cos,
        Lerp, InverseLerp, Remap, Step, SmoothStep, If,
    }

    [Serializable]
    public struct Instr
    {
        public OpCode Op;
        public int Arg;
        public float Value;

        public Instr(OpCode op, int arg = 0, float value = 0f)
        {
            Op = op;
            Arg = arg;
            Value = value;
        }

        public static Instr Constant(float value) => new(OpCode.Const, 0, value);

        /// <summary>How many values the instruction pops and pushes.</summary>
        public readonly (int pop, int push) StackEffect => Op switch {
            OpCode.Const or OpCode.Input or OpCode.Param or OpCode.Slot => (0, 1),
            OpCode.Curve or OpCode.Neg or OpCode.Not or OpCode.Clamp01 or OpCode.Abs or OpCode.Sign or OpCode.Floor
                or OpCode.Ceil or OpCode.Round or OpCode.Sqrt or OpCode.Exp or OpCode.Log or OpCode.Sin
                or OpCode.Cos => (1, 1),
            OpCode.Clamp or OpCode.Lerp or OpCode.InverseLerp or OpCode.SmoothStep or OpCode.If => (3, 1),
            OpCode.Remap => (5, 1),
            _ => (2, 1),
        };
    }

    /// <summary>A slice of a brain's instruction array.</summary>
    [Serializable]
    public struct ProgramRange
    {
        public int Start;
        public int Length;

        public ProgramRange(int start, int length)
        {
            Start = start;
            Length = length;
        }

        public readonly bool IsEmpty => Length <= 0;
    }

    /// <summary>What a program can read from the world while it runs.</summary>
    public interface IUtilityEnvironment
    {
        float ReadInput(int index);
        float ReadParameter(int index);
        float EvaluateCurve(int index, float x);
    }

    /// <summary>
    /// Runs compiled value programs with a small stack on the C# stack: no allocations, re-entrant (an input may run
    /// another program for one of its own parameters).
    /// </summary>
    public static class UtilityVM
    {
        public const int MaxStack = 32;

        public static float Run<TEnv>(Instr[] program, ProgramRange range, ref TEnv env)
            where TEnv : IUtilityEnvironment
        {
            if (range.IsEmpty)
                return 0f;
            return Run(new ReadOnlySpan<Instr>(program, range.Start, range.Length), ref env);
        }

        public static float Run<TEnv>(ReadOnlySpan<Instr> program, ref TEnv env) where TEnv : IUtilityEnvironment
        {
            Span<float> stack = stackalloc float[MaxStack];
            int top = 0;
            for (int i = 0; i < program.Length; i++) {
                var instr = program[i];
                switch (instr.Op) {
                    case OpCode.Const: stack[top++] = instr.Value; break;
                    case OpCode.Input: stack[top++] = Finite(env.ReadInput(instr.Arg)); break;
                    case OpCode.Param: stack[top++] = Finite(env.ReadParameter(instr.Arg)); break;
                    case OpCode.Slot: stack[top++] = 0f; break;
                    case OpCode.Curve: stack[top - 1] = env.EvaluateCurve(instr.Arg, stack[top - 1]); break;
                    case OpCode.Neg: stack[top - 1] = -stack[top - 1]; break;
                    case OpCode.Not: stack[top - 1] = Truth(stack[top - 1]) ? 0f : 1f; break;
                    case OpCode.Clamp01: stack[top - 1] = Mathf.Clamp01(stack[top - 1]); break;
                    case OpCode.Abs: stack[top - 1] = MathF.Abs(stack[top - 1]); break;
                    case OpCode.Sign: stack[top - 1] = MathF.Sign(stack[top - 1]); break;
                    case OpCode.Floor: stack[top - 1] = MathF.Floor(stack[top - 1]); break;
                    case OpCode.Ceil: stack[top - 1] = MathF.Ceiling(stack[top - 1]); break;
                    case OpCode.Round: stack[top - 1] = MathF.Round(stack[top - 1]); break;
                    case OpCode.Sqrt: stack[top - 1] = stack[top - 1] > 0f ? MathF.Sqrt(stack[top - 1]) : 0f; break;
                    case OpCode.Exp: stack[top - 1] = Finite(MathF.Exp(stack[top - 1])); break;
                    case OpCode.Log: stack[top - 1] = stack[top - 1] > 0f ? MathF.Log(stack[top - 1]) : 0f; break;
                    case OpCode.Sin: stack[top - 1] = MathF.Sin(stack[top - 1]); break;
                    case OpCode.Cos: stack[top - 1] = MathF.Cos(stack[top - 1]); break;
                    case OpCode.Clamp: {
                        float max = stack[--top], min = stack[--top];
                        stack[top - 1] = Mathf.Clamp(stack[top - 1], min, max);
                        break;
                    }
                    case OpCode.Lerp: {
                        float t = stack[--top], b = stack[--top];
                        stack[top - 1] = stack[top - 1] + (b - stack[top - 1]) * t;
                        break;
                    }
                    case OpCode.InverseLerp: {
                        float v = stack[--top], b = stack[--top], a = stack[top - 1];
                        stack[top - 1] = MathF.Abs(b - a) > 1e-6f ? (v - a) / (b - a) : 0f;
                        break;
                    }
                    case OpCode.SmoothStep: {
                        float x = stack[--top], b = stack[--top], a = stack[top - 1];
                        float t = MathF.Abs(b - a) > 1e-6f ? Mathf.Clamp01((x - a) / (b - a)) : (x >= b ? 1f : 0f);
                        stack[top - 1] = t * t * (3f - 2f * t);
                        break;
                    }
                    case OpCode.If: {
                        float otherwise = stack[--top], then = stack[--top];
                        stack[top - 1] = Truth(stack[top - 1]) ? then : otherwise;
                        break;
                    }
                    case OpCode.Remap: {
                        float toMax = stack[--top], toMin = stack[--top], fromMax = stack[--top], fromMin = stack[--top];
                        float x = stack[top - 1];
                        float t = MathF.Abs(fromMax - fromMin) > 1e-6f ? (x - fromMin) / (fromMax - fromMin) : 0f;
                        stack[top - 1] = toMin + (toMax - toMin) * t;
                        break;
                    }
                    default: {
                        float b = stack[--top], a = stack[top - 1];
                        stack[top - 1] = Binary(instr.Op, a, b);
                        break;
                    }
                }
            }
            return top > 0 ? Finite(stack[top - 1]) : 0f;
        }

        private static float Binary(OpCode op, float a, float b) => op switch {
            OpCode.Add => a + b,
            OpCode.Sub => a - b,
            OpCode.Mul => a * b,
            OpCode.Div => b != 0f ? a / b : 0f,
            OpCode.Mod => b != 0f ? a % b : 0f,
            OpCode.Less => a < b ? 1f : 0f,
            OpCode.Greater => a > b ? 1f : 0f,
            OpCode.LessEqual => a <= b ? 1f : 0f,
            OpCode.GreaterEqual => a >= b ? 1f : 0f,
            OpCode.Equal => MathF.Abs(a - b) < 1e-6f ? 1f : 0f,
            OpCode.NotEqual => MathF.Abs(a - b) >= 1e-6f ? 1f : 0f,
            OpCode.And => Truth(a) && Truth(b) ? 1f : 0f,
            OpCode.Or => Truth(a) || Truth(b) ? 1f : 0f,
            OpCode.Min => MathF.Min(a, b),
            OpCode.Max => MathF.Max(a, b),
            OpCode.Pow => Finite(a < 0f ? 0f : MathF.Pow(a, b)),
            OpCode.Step => b >= a ? 1f : 0f,
            _ => 0f,
        };

        private static bool Truth(float value) => value > 0.5f;

        private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;

        /// <summary>The deepest the stack gets, or -1 when the program pops more than it pushed.</summary>
        public static int MeasureStack(ReadOnlySpan<Instr> program)
        {
            int depth = 0, max = 0;
            foreach (var instr in program) {
                var (pop, push) = instr.StackEffect;
                depth -= pop;
                if (depth < 0)
                    return -1;
                depth += push;
                max = Math.Max(max, depth);
            }
            return depth == 1 ? max : -1;
        }
    }
}
