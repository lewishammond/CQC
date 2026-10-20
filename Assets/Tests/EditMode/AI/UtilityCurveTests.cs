using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class UtilityCurveTests
    {
        [Test]
        public void LinearCurve_MapsAndClamps()
        {
            var curve = new LinearCurve(2f);
            Assert.That(curve.Evaluate(0.25f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(curve.Evaluate(0.9f), Is.EqualTo(1f), "Output is clamped to 1.");
            Assert.That(curve.Evaluate(-3f), Is.EqualTo(0f), "Input is clamped to 0.");
        }

        [Test]
        public void Invert_FlipsOutput_SoHighSpeedLowersShooting()
        {
            var curve = new LinearCurve { Invert = true };
            Assert.That(curve.Evaluate(1f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(curve.Evaluate(0.2f), Is.EqualTo(0.8f).Within(1e-5f));
        }

        [Test]
        public void ShapedCurves_StayInRangeAndHitExpectedPoints()
        {
            Assert.That(new PolynomialCurve(2f).Evaluate(0.5f), Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(new LogisticCurve(10f, 0.5f).Evaluate(0.5f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(new LogitCurve().Evaluate(0.5f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(new SineCurve().Evaluate(0.5f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(new StepCurve(0.6f).Evaluate(0.59f), Is.EqualTo(0f));
            Assert.That(new StepCurve(0.6f).Evaluate(0.6f), Is.EqualTo(1f));
            Assert.That(new CustomCurve(AnimationCurve.Constant(0f, 1f, 0.3f)).Evaluate(0.7f), Is.EqualTo(0.3f).Within(1e-5f));

            foreach (IResponseCurve curve in new IResponseCurve[] { new LogitCurve(), new LogisticCurve(), new PolynomialCurve(0.5f) })
            {
                for (float x = 0f; x <= 1f; x += 0.05f)
                    Assert.That(curve.Evaluate(x), Is.InRange(0f, 1f), $"{curve.GetType().Name} at {x}");
            }
        }

        [Test]
        public void RawInput_PassesPureValueThrough()
        {
            var trace = new InputTrace();
            var clamped = new UtilityInput(new FakeValueProvider(0.4f), UtilityInputMode.Raw);
            Assert.That(clamped.Evaluate(null, ref trace), Is.EqualTo(0.4f).Within(1e-5f));

            var unclamped = new UtilityInput(new FakeValueProvider(7f), UtilityInputMode.Raw, clamp01: false);
            Assert.That(unclamped.Evaluate(null, ref trace), Is.EqualTo(7f));
            Assert.That(trace.Raw, Is.EqualTo(7f));
        }

        [Test]
        public void NormalisedInput_RemapsMinMax()
        {
            var trace = new InputTrace();
            var input = new UtilityInput(new FakeValueProvider(15f), UtilityInputMode.Normalised, 10f, 20f);
            Assert.That(input.Evaluate(null, ref trace), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(trace.Normalised, Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void CurveInput_NormalisesThenCurves()
        {
            var trace = new InputTrace();
            var speedToShoot = new UtilityInput(new FakeValueProvider(30f), UtilityInputMode.Curve, 0f, 40f,
                new LinearCurve { Invert = true });
            Assert.That(speedToShoot.Evaluate(null, ref trace), Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(trace.Raw, Is.EqualTo(30f));
            Assert.That(trace.Normalised, Is.EqualTo(0.75f).Within(1e-5f));
        }
    }
}
