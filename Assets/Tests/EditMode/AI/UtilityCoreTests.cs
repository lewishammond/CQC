using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Tests
{
    public class ResponseCurveTests
    {
        [Test]
        public void Linear_ReturnsInput()
        {
            var curve = ResponseCurve.Linear;

            Assert.AreEqual(0f, curve.Evaluate(0f), 1e-5f);
            Assert.AreEqual(0.25f, curve.Evaluate(0.25f), 1e-5f);
            Assert.AreEqual(1f, curve.Evaluate(1f), 1e-5f);
        }

        [Test]
        public void Evaluate_ClampsInputAndOutputToZeroOne()
        {
            var curve = ResponseCurve.Linear;

            Assert.AreEqual(0f, curve.Evaluate(-3f), 1e-5f);
            Assert.AreEqual(1f, curve.Evaluate(7f), 1e-5f);
            Assert.AreEqual(0f, curve.Evaluate(float.NaN), 1e-5f);
        }

        [Test]
        public void Invert_FlipsOutput()
        {
            var curve = ResponseCurve.Linear;
            curve.Invert = true;

            Assert.AreEqual(0.75f, curve.Evaluate(0.25f), 1e-5f);
        }

        [Test]
        public void Step_SwitchesAtShift()
        {
            var curve = ResponseCurve.Step;

            Assert.AreEqual(0f, curve.Evaluate(0.4f), 1e-5f);
            Assert.AreEqual(1f, curve.Evaluate(0.6f), 1e-5f);
        }

        [Test]
        public void Logistic_IsHalfAtShiftAndRises()
        {
            var curve = ResponseCurve.Logistic;

            Assert.AreEqual(0.5f, curve.Evaluate(0.5f), 0.02f);
            Assert.Less(curve.Evaluate(0.2f), curve.Evaluate(0.8f));
        }

        [Test]
        public void Custom_SamplesBakedAnimationCurve()
        {
            var samples = new float[ResponseCurve.CustomSampleCount];
            ResponseCurve.Bake(AnimationCurve.Linear(0f, 1f, 1f, 0f), samples, 0);
            var curve = new ResponseCurve { Type = ResponseCurveType.Custom, SampleOffset = 0 };

            Assert.AreEqual(1f, curve.Evaluate(0f, samples), 0.02f);
            Assert.AreEqual(0.5f, curve.Evaluate(0.5f, samples), 0.02f);
            Assert.AreEqual(0f, curve.Evaluate(1f, samples), 0.02f);
        }
    }

    public class FormulaTests
    {
        private struct SlotEnvironment : IUtilityEnvironment
        {
            public float A;
            public float B;

            public float ReadInput(int index) => index == 0 ? A : B;
            public float ReadParameter(int index) => 0f;
            public float EvaluateCurve(int index, float x) => x;
        }

        private static Instr[] CompileWithSlotsAsInputs(string source)
        {
            var diagnostics = new List<FormulaDiagnostic>();
            var formula = Formula.Compile(source, diagnostics);
            Assert.IsEmpty(diagnostics, string.Join("\n", diagnostics));
            var program = (Instr[])formula.Program.Clone();
            for (int i = 0; i < program.Length; i++) {
                if (program[i].Op == OpCode.Slot)
                    program[i].Op = OpCode.Input;
            }
            return program;
        }

        [Test]
        public void Compile_HonoursPrecedence()
        {
            var program = CompileWithSlotsAsInputs("a + b * 2");
            var env = new SlotEnvironment { A = 1f, B = 3f };

            Assert.AreEqual(7f, UtilityVM.Run(program, ref env), 1e-5f);
        }

        [Test]
        public void Compile_CollectsNamedInputsInOrder()
        {
            var formula = Formula.Compile("health * 2 - danger", new List<FormulaDiagnostic>());

            CollectionAssert.AreEqual(new[] { "health", "danger" }, formula.Inputs);
        }

        [Test]
        public void Compile_FunctionsAndConstants()
        {
            var program = CompileWithSlotsAsInputs("clamp01(a) + min(b, 1) + floor(pi)");
            var env = new SlotEnvironment { A = 4f, B = 0.5f };

            Assert.AreEqual(1f + 0.5f + 3f, UtilityVM.Run(program, ref env), 1e-5f);
        }

        [Test]
        public void Compile_ReportsErrorWithColumn()
        {
            var diagnostics = new List<FormulaDiagnostic>();

            Formula.Compile("a + * b", diagnostics);

            Assert.IsNotEmpty(diagnostics);
            Assert.AreEqual(4, diagnostics[0].Column);
        }

        [Test]
        public void Compile_ReportsUnknownFunction()
        {
            var diagnostics = new List<FormulaDiagnostic>();

            Formula.Compile("wobble(a)", diagnostics);

            Assert.IsNotEmpty(diagnostics);
        }

        [Test]
        public void Run_DivideByZeroGivesZero()
        {
            var program = CompileWithSlotsAsInputs("a / b");
            var env = new SlotEnvironment { A = 1f, B = 0f };

            Assert.AreEqual(0f, UtilityVM.Run(program, ref env));
        }

        [Test]
        public void Run_DoesNotAllocate()
        {
            var program = CompileWithSlotsAsInputs("lerp(a, b, 0.5) * max(a, b) + sqrt(abs(a - b))");
            var env = new SlotEnvironment { A = 2f, B = 6f };
            UtilityVM.Run(program, ref env);

            long before = GC.GetAllocatedBytesForCurrentThread();
            float total = 0f;
            for (int i = 0; i < 1000; i++)
                total += UtilityVM.Run(program, ref env);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.AreEqual(0, allocated);
            Assert.Greater(total, 0f);
        }

        [Test]
        public void MeasureStack_RejectsUnbalancedProgram()
        {
            var program = new[] { new Instr(OpCode.Add) };

            Assert.AreEqual(-1, UtilityVM.MeasureStack(program));
        }
    }

    public class UtilityScoringTests
    {
        [Test]
        public void Compensate_SingleConsiderationIsUnchanged()
        {
            Assert.AreEqual(0.4f, UtilityScoring.Compensate(0.4f, 1), 1e-5f);
        }

        [Test]
        public void Compensate_RaisesScoresWhenManyConsiderations()
        {
            float compensated = UtilityScoring.Compensate(0.5f, 4);

            Assert.Greater(compensated, 0.5f);
            Assert.LessOrEqual(compensated, 1f);
            Assert.AreEqual(0f, UtilityScoring.Compensate(0f, 4));
            Assert.AreEqual(1f, UtilityScoring.Compensate(1f, 4), 1e-5f);
        }

        [Test]
        public void Select_TopOneAlwaysPicksBest()
        {
            var random = new BotRandom(42);
            Span<int> scratch = stackalloc int[4];

            int chosen = OptionSelector.Select(new[] { 0.2f, 0.9f, 0.5f }, 1, 1f, ref random, scratch);

            Assert.AreEqual(1, chosen);
        }

        [Test]
        public void Select_NothingAboveZeroGivesMinusOne()
        {
            var random = new BotRandom(42);
            Span<int> scratch = stackalloc int[4];

            Assert.AreEqual(-1, OptionSelector.Select(new[] { 0f, 0f }, 3, 0.5f, ref random, scratch));
        }

        [Test]
        public void Select_TopFewNeverPicksBelowThreshold()
        {
            var random = new BotRandom(7);
            Span<int> scratch = stackalloc int[4];
            var scores = new[] { 1f, 0.95f, 0.1f, 0.9f };
            var picked = new bool[scores.Length];

            for (int i = 0; i < 500; i++)
                picked[OptionSelector.Select(scores, 3, 0.8f, ref random, scratch)] = true;

            Assert.IsTrue(picked[0] && picked[1] && picked[3]);
            Assert.IsFalse(picked[2]);
        }
    }
}
