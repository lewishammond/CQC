using CQC.Game.Props;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Levels.Tests
{
    public class AsteroidSpinTests
    {
        [Test]
        public void SameSpotGivesSameSpin()
        {
            var a = AsteroidSpin.CreateParams(new Vector2(12.34f, -5.6f), 2f, 8f, 0.35f, 10f);
            var b = AsteroidSpin.CreateParams(new Vector2(12.34f, -5.6f), 2f, 8f, 0.35f, 10f);

            Assert.AreEqual(a.BaseSpin, b.BaseSpin);
            Assert.AreEqual(a.Phase, b.Phase);
        }

        [Test]
        public void SpinStaysInsideRangeAndBothDirectionsOccur()
        {
            bool clockwise = false, anticlockwise = false;
            for (int i = 0; i < 200; i++)
            {
                var spin = AsteroidSpin.CreateParams(new Vector2(i * 1.7f, i * -0.9f), 2f, 8f, 0f, 10f);
                float speed = Mathf.Abs(spin.BaseSpin);
                Assert.That(speed, Is.InRange(2f, 8f));
                clockwise |= spin.BaseSpin < 0f;
                anticlockwise |= spin.BaseSpin > 0f;
            }

            Assert.IsTrue(clockwise && anticlockwise);
        }

        [Test]
        public void WobbleSwingsSpeedAroundBase()
        {
            var spin = new AsteroidSpinSystem.SpinParams { BaseSpin = 4f, Wobble = 0.5f, Frequency = Mathf.PI, Phase = 0f };

            Assert.AreEqual(4f, AsteroidSpinSystem.SpinAt(spin, 0f), 1e-4f);
            Assert.AreEqual(6f, AsteroidSpinSystem.SpinAt(spin, 0.5f), 1e-4f);
            Assert.AreEqual(2f, AsteroidSpinSystem.SpinAt(spin, 1.5f), 1e-4f);
        }

        [Test]
        public void RockCountsAsSeenWhileAnyPartOverlapsTheView()
        {
            var view = new AsteroidSpinSystem.View { Min = new float2(-10f, -5f), Max = new float2(10f, 5f), CullingMask = ~0 };

            Assert.IsTrue(AsteroidSpinSystem.InView(view, new float2(0f, 0f), 1f));
            Assert.IsTrue(AsteroidSpinSystem.InView(view, new float2(12f, 0f), 2.5f), "Edge overlapping the right side");
            Assert.IsTrue(AsteroidSpinSystem.InView(view, new float2(0f, -7f), 2.5f), "Edge overlapping the bottom");
            Assert.IsFalse(AsteroidSpinSystem.InView(view, new float2(12f, 0f), 1.5f), "Clear of the right side");
            Assert.IsFalse(AsteroidSpinSystem.InView(view, new float2(0f, 8f), 2f), "Clear of the top");
        }

        [Test]
        public void OnlyKnockedRocksInViewAreInterpolatedWithHysteresis()
        {
            const byte hidden = AsteroidSpinSystem.Hidden, shown = AsteroidSpinSystem.Shown, moving = AsteroidSpinSystem.Moving;

            Assert.AreEqual(hidden, AsteroidSpinSystem.WriteStateFor(false, true, 50f, 0f, moving), "Off-screen never writes");
            Assert.AreEqual(shown, AsteroidSpinSystem.WriteStateFor(true, false, 50f, 0f, shown), "Kinematic rocks never interpolate");
            Assert.AreEqual(shown, AsteroidSpinSystem.WriteStateFor(true, true, 0.1f, 8f, shown), "A slow spin writes its current pose");
            Assert.AreEqual(moving, AsteroidSpinSystem.WriteStateFor(true, true, 3f, 0f, shown), "Knocked into a drift");
            Assert.AreEqual(moving, AsteroidSpinSystem.WriteStateFor(true, true, 0f, 200f, shown), "Knocked into a fast spin");
            Assert.AreEqual(moving, AsteroidSpinSystem.WriteStateFor(true, true, 0.8f, 0f, moving), "Stays interpolated while slowing");
            Assert.AreEqual(shown, AsteroidSpinSystem.WriteStateFor(true, true, 0.8f, 0f, shown), "Doesn't start below the threshold");
            Assert.AreEqual(shown, AsteroidSpinSystem.WriteStateFor(true, true, 0.3f, 0f, moving), "Settles once slow");
        }
    }
}
