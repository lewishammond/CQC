using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.CameraFraming.Tests
{
    public sealed class ShipCameraFramingMathTests
    {
        [Test]
        public void FitZoom_PointAlreadyOnScreen_DoesNotZoom()
        {
            Assert.That(ShipCameraFramingMath.FitZoom(new Vector2(2f, 2f), 1f, 10f, 16f / 9f), Is.EqualTo(1f));
        }

        [Test]
        public void FitZoom_PointOffScreen_PullsBackJustEnoughToFitWithPadding()
        {
            const float halfHeight = 10f;
            const float padding = 2f;
            float zoom = ShipCameraFramingMath.FitZoom(new Vector2(0f, 18f), padding, halfHeight, 1f);

            Assert.That(zoom, Is.EqualTo(2f).Within(1e-5f));
            Assert.That(halfHeight * zoom, Is.GreaterThanOrEqualTo(18f + padding - 1e-4f));
        }

        [Test]
        public void FitZoom_WideScreen_UsesWidthForSidewaysOffsets()
        {
            float zoom = ShipCameraFramingMath.FitZoom(new Vector2(30f, 0f), 0f, 10f, 2f);
            Assert.That(zoom, Is.EqualTo(1.5f).Within(1e-5f));
        }

        [Test]
        public void RadiusWeight_OutsideRadius_ContributesNothing()
        {
            Assert.That(ShipCameraFramingMath.RadiusWeight(30f, 25f, 6f), Is.EqualTo(0f));
            Assert.That(ShipCameraFramingMath.RadiusWeight(25f, 25f, 6f), Is.EqualTo(0f));
        }

        [Test]
        public void RadiusWeight_WellInside_IsFull_AndFadesAtTheEdge()
        {
            Assert.That(ShipCameraFramingMath.RadiusWeight(5f, 25f, 6f), Is.EqualTo(1f));
            float edge = ShipCameraFramingMath.RadiusWeight(22f, 25f, 6f);
            Assert.That(edge, Is.GreaterThan(0f).And.LessThan(1f));
        }

        [Test]
        public void AttackerRecency_DecaysToZeroOverMemory()
        {
            Assert.That(ShipCameraFramingMath.AttackerRecency(0f, 3f), Is.EqualTo(1f));
            Assert.That(ShipCameraFramingMath.AttackerRecency(1.5f, 3f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(ShipCameraFramingMath.AttackerRecency(3f, 3f), Is.EqualTo(0f));
            Assert.That(ShipCameraFramingMath.AttackerRecency(10f, 3f), Is.EqualTo(0f));
        }

        [Test]
        public void ClampLean_NeverExceedsCap()
        {
            Vector2 lean = ShipCameraFramingMath.ClampLean(new Vector2(30f, 40f), 5f);
            Assert.That(lean.magnitude, Is.EqualTo(5f).Within(1e-4f));
            Assert.That(ShipCameraFramingMath.ClampLean(new Vector2(1f, 1f), 5f), Is.EqualTo(new Vector2(1f, 1f)));
        }

        [Test]
        public void SpeedZoom_BelowStartIsNone_FullSpeedAddsAmount()
        {
            var linear = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            Assert.That(ShipCameraFramingMath.SpeedZoom(2f, 12f, 0.3f, 1.4f, 0.15f, linear), Is.EqualTo(1f));
            Assert.That(ShipCameraFramingMath.SpeedZoom(12f * 1.4f, 12f, 0.3f, 1.4f, 0.15f, linear), Is.EqualTo(1.15f).Within(1e-5f));
            Assert.That(ShipCameraFramingMath.SpeedZoom(100f, 12f, 0.3f, 1.4f, 0.15f, linear), Is.EqualTo(1.15f).Within(1e-5f));
        }
    }
}
