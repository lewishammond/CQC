using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using CQC.Game.AI.Utility.Curves.Editor;
using CQC.Game.AI.Utility.Curves;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class ResponseCurveTests
    {
        private static ShapedResponseCurve Shape(ResponseShape shape, float from = 0f, float to = 40f) =>
            new(shape, from, to);

        [TestCase(ResponseShape.Linear)]
        [TestCase(ResponseShape.Smooth)]
        [TestCase(ResponseShape.SCurve)]
        [TestCase(ResponseShape.Exponential)]
        [TestCase(ResponseShape.Logarithmic)]
        [TestCase(ResponseShape.Step)]
        public void RisingShapes_RunFromLowToHighAcrossTheRange(ResponseShape shape)
        {
            ShapedResponseCurve curve = Shape(shape);
            Assert.That(curve.Evaluate(0f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(curve.Evaluate(40f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(ResponseCurves.StaysInScoreRange(curve), Is.True);
        }

        [Test]
        public void Shapes_BendWhereExpected()
        {
            Assert.That(Shape(ResponseShape.Linear).Evaluate(10f), Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(Shape(ResponseShape.SCurve).Evaluate(20f), Is.EqualTo(0.5f).Within(1e-4f), "S-curve crosses half at Midpoint.");
            Assert.That(Shape(ResponseShape.Exponential).Evaluate(20f), Is.LessThan(0.5f), "Slow start.");
            Assert.That(Shape(ResponseShape.Logarithmic).Evaluate(20f), Is.GreaterThan(0.5f), "Fast start.");
            Assert.That(Shape(ResponseShape.Step).Evaluate(19f), Is.EqualTo(0f));
            Assert.That(Shape(ResponseShape.Step).Evaluate(21f), Is.EqualTo(1f));

            ShapedResponseCurve bell = Shape(ResponseShape.Bell);
            Assert.That(bell.Evaluate(20f), Is.EqualTo(1f).Within(1e-4f), "Bell peaks at Midpoint.");
            Assert.That(bell.Evaluate(5f), Is.LessThan(0.5f));
            Assert.That(bell.Evaluate(35f), Is.LessThan(0.5f));
        }

        [Test]
        public void FlipLowHighAndClamping()
        {
            var curve = new ShapedResponseCurve(ResponseShape.Linear, 0f, 40f, flip: true) { Low = 0.2f, High = 0.8f };
            Assert.That(curve.Evaluate(0f), Is.EqualTo(0.8f).Within(1e-4f), "Flipped: highest at the start.");
            Assert.That(curve.Evaluate(40f), Is.EqualTo(0.2f).Within(1e-4f));
            Assert.That(curve.Evaluate(-10f), Is.EqualTo(0.8f).Within(1e-4f), "Below From scores as From.");
            Assert.That(curve.Evaluate(100f), Is.EqualTo(0.2f).Within(1e-4f), "Above To scores as To.");
        }

        [Test]
        public void SteepnessAndMidpointMoveTheBend()
        {
            ShapedResponseCurve gentle = Shape(ResponseShape.SCurve);
            var sharp = new ShapedResponseCurve(ResponseShape.SCurve, 0f, 40f) { Steepness = 3f };
            Assert.That(sharp.Evaluate(15f), Is.LessThan(gentle.Evaluate(15f)));

            var late = new ShapedResponseCurve(ResponseShape.Step, 0f, 40f) { Midpoint = 0.75f };
            Assert.That(late.Evaluate(25f), Is.EqualTo(0f));
            Assert.That(late.Evaluate(31f), Is.EqualTo(1f));
        }

        [Test]
        public void Describe_NamesRangeUnitAndShape()
        {
            Assert.That(Shape(ResponseShape.SCurve).Describe("m/s"), Is.EqualTo("0–40 m/s · S-curve, rising"));
            Assert.That(new ShapedResponseCurve(ResponseShape.Linear, 0f, 60f, flip: true).Describe("m"), Is.EqualTo("0–60 m · Linear, falling"));
            Assert.That(Shape(ResponseShape.Bell).Describe(), Is.EqualTo("0–40 · peak at 20"));
            Assert.That(new ShapedResponseCurve(ResponseShape.Bell, 0f, 40f, flip: true).Describe(), Is.EqualTo("0–40 · dip at 20"));
            Assert.That(Shape(ResponseShape.Step).Describe(), Is.EqualTo("0–40 · step up at 20"));
            Assert.That(new ShapedResponseCurve { Low = 0.5f, High = 0.5f }.Describe(), Is.EqualTo("0–1 · flat"));
            Assert.That(PointsResponseCurve.Linear(0f, 1f, 50f, 0f).Describe("m"), Is.EqualTo("0–50 m · falling"));
        }

        [Test]
        public void Constant_OnlyWhenEveryValueScoresTheSame()
        {
            Assert.That(new ShapedResponseCurve { Low = 0.5f, High = 0.5f }.IsConstant, Is.True);
            Assert.That(Shape(ResponseShape.Linear).IsConstant, Is.False);
            Assert.That(new PointsResponseCurve(new Keyframe(0f, 0.5f)).IsConstant, Is.True);
        }

        [Test]
        public void Clone_IsIndependent()
        {
            ShapedResponseCurve original = Shape(ResponseShape.Linear);
            var copy = (ShapedResponseCurve)original.Clone();
            copy.To = 10f;
            Assert.That(original.To, Is.EqualTo(40f));
        }

        [Test]
        public void SampledPoints_TraceTheShape()
        {
            ShapedResponseCurve shape = Shape(ResponseShape.Smooth);
            PointsResponseCurve points = PointsResponseCurve.Sample(shape, 9);
            Assert.That(points.Start, Is.EqualTo(0f));
            Assert.That(points.End, Is.EqualTo(40f));
            for (float x = 0f; x <= 40f; x += 5f)
                Assert.That(points.Evaluate(x), Is.EqualTo(shape.Evaluate(x)).Within(0.03f), $"at {x}");
        }

        [Test]
        public void SampledPreset_KeepsItsShape()
        {
            var shape = new ShapedResponseCurve(ResponseShape.SCurve, 0f, 40f) { Steepness = 0.6f };
            PointsResponseCurve points = PointsResponseCurve.Sample(shape, 9);
            for (float x = 0f; x <= 40f; x += 2.5f)
                Assert.That(points.Evaluate(x), Is.EqualTo(shape.Evaluate(x)).Within(0.02f), $"at {x}");
        }

        [TestCase(ResponseShape.Linear)]
        [TestCase(ResponseShape.Smooth)]
        [TestCase(ResponseShape.SCurve)]
        [TestCase(ResponseShape.Bell)]
        [TestCase(ResponseShape.Exponential)]
        [TestCase(ResponseShape.Logarithmic)]
        [TestCase(ResponseShape.Step)]
        public void ShapeCopiedToPoints_MatchesIt(ResponseShape kind)
        {
            var shape = new ShapedResponseCurve(kind, 0f, 40f, flip: true) { Steepness = 1.5f, Midpoint = 0.4f, Low = 0.1f, High = 0.9f };
            PointsResponseCurve points = shape.ToPoints();
            for (float x = 0f; x <= 40f; x += 0.5f)
            {
                if (kind == ResponseShape.Step && Mathf.Abs(x - 16f) < 0.01f)
                    continue; // The corner itself.
                Assert.That(points.Evaluate(x), Is.EqualTo(shape.Evaluate(x)).Within(0.02f), $"at {x}");
            }
        }

        [Test]
        public void DifferentSlopes_BreakThePoint()
        {
            var curve = PointsResponseCurve.Linear(0f, 0f, 1f, 1f).Points;
            curve.AddKey(0.5f, 0.5f);
            ResponseCurveView.SetTangents(curve, 1, 0f, 2f);
            Assert.That(AnimationUtility.GetKeyBroken(curve, 1), Is.True);
            Assert.That(curve[1].outTangent, Is.EqualTo(2f));
            ResponseCurveView.SetTangents(curve, 1, 1f, 1f);
            Assert.That(AnimationUtility.GetKeyBroken(curve, 1), Is.False);
        }

        [Test]
        public void Evaluate_DoesNotAllocate()
        {
            IResponseCurve[] curves =
            {
                Shape(ResponseShape.SCurve), Shape(ResponseShape.Bell), Shape(ResponseShape.Exponential),
                PointsResponseCurve.Linear(0f, 0f, 1f, 1f),
            };
            float sum = 0f;
            foreach (IResponseCurve curve in curves)
                sum += curve.Evaluate(0.5f); // Warm up.

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                foreach (IResponseCurve curve in curves)
                    sum += curve.Evaluate(i * 0.04f);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero);
            Assert.That(sum, Is.GreaterThan(0f));
        }
    }
}
