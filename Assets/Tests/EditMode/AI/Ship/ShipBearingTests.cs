using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    public sealed class ShipBearingTests
    {
        [Test]
        public void Error_StaysWithinMaxError()
        {
            float seed = ShipBearings.Seed(17, 42);
            for (float t = 0f; t < 120f; t += 0.37f)
            {
                float error = ShipBearings.ErrorDegrees(seed, t, 25f, 4f, 0f, 0.3f);
                Assert.That(Mathf.Abs(error), Is.LessThanOrEqualTo(25f + 1e-4f));
            }
        }

        [Test]
        public void Error_DriftsSmoothly()
        {
            float seed = ShipBearings.Seed(3, 9);
            float step = 1f / 15f;
            for (float t = 0f; t < 60f; t += step)
            {
                float a = ShipBearings.ErrorDegrees(seed, t, 25f, 4f, 0f, 0.3f);
                float b = ShipBearings.ErrorDegrees(seed, t + step, 25f, 4f, 0f, 0.3f);
                Assert.That(Mathf.Abs(b - a), Is.LessThan(3f), $"jumped at t = {t}");
            }
        }

        [Test]
        public void Error_AveragesNearZero()
        {
            float seed = ShipBearings.Seed(5, 11);
            float sum = 0f;
            int count = 0;
            for (float t = 0f; t < 2000f; t += 0.5f, count++)
                sum += ShipBearings.ErrorDegrees(seed, t, 25f, 4f, 0f, 0.3f);
            Assert.That(Mathf.Abs(sum / count), Is.LessThan(5f));
        }

        [Test]
        public void Error_ShrinksWhenNear()
        {
            float seed = ShipBearings.Seed(1, 2);
            for (float t = 0f; t < 30f; t += 0.5f)
            {
                float far = ShipBearings.ErrorDegrees(seed, t, 25f, 4f, 0f, 0.3f);
                float near = ShipBearings.ErrorDegrees(seed, t, 25f, 4f, 1f, 0.3f);
                Assert.That(near, Is.EqualTo(far * 0.3f).Within(1e-4f));
            }
        }

        [Test]
        public void Error_IsZeroWithoutMaxError()
        {
            Assert.That(ShipBearings.ErrorDegrees(ShipBearings.Seed(1, 2), 10f, 0f, 4f, 0f, 0.3f), Is.EqualTo(0f));
        }

        [Test]
        public void Strength_IsOneNearAndZeroFar()
        {
            Assert.That(ShipBearings.Strength(5f, 15f, 80f, 3), Is.EqualTo(1f));
            Assert.That(ShipBearings.Strength(200f, 15f, 80f, 3), Is.EqualTo(0f));
        }

        [Test]
        public void Strength_SnapsToSteps()
        {
            for (float d = 0f; d < 100f; d += 1.3f)
            {
                float s = ShipBearings.Strength(d, 15f, 80f, 3);
                Assert.That(s == 0f || s == 0.5f || s == 1f, $"{s} at {d} m");
            }
        }

        [Test]
        public void Misjudge_RotatesCounterClockwise()
        {
            Vector2 turned = ShipBearings.Misjudge(Vector2.right, 90f);
            Assert.That(turned.x, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(turned.y, Is.EqualTo(1f).Within(1e-5f));
        }
    }
}
