using CQC.Game.AI.Ship.Modes;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    public sealed class HillGeometryTests
    {
        private static readonly Vector2 Centre = new(10f, -5f);
        private const float Radius = 8f;

        [Test]
        public void ClampInside_KeepsPointsInsideTheShare()
        {
            Vector2 point = Centre + new Vector2(2f, 1f);
            Assert.That(HillGeometry.ClampInside(Centre, Radius, point, 0.7f), Is.EqualTo(point));
        }

        [Test]
        public void ClampInside_PullsAFarIntruderBackToTheShareOnItsSide()
        {
            Vector2 intruder = Centre + new Vector2(0f, 30f);
            Vector2 spot = HillGeometry.ClampInside(Centre, Radius, intruder, 0.7f);
            Assert.That(Vector2.Distance(spot, Centre), Is.EqualTo(Radius * 0.7f).Within(1e-4f));
            Assert.That(spot.y, Is.GreaterThan(Centre.y));
        }

        [Test]
        public void WillDriftOut_OnlyWhenMovingOutwardPastTheShare()
        {
            Vector2 nearEdge = Centre + new Vector2(5f, 0f);
            Assert.That(HillGeometry.WillDriftOut(Centre, Radius, nearEdge, new Vector2(10f, 0f), 0.6f, 0.75f), Is.True);
            Assert.That(HillGeometry.WillDriftOut(Centre, Radius, nearEdge, new Vector2(-10f, 0f), 0.6f, 0.75f), Is.False);
            Assert.That(HillGeometry.WillDriftOut(Centre, Radius, Centre, new Vector2(1f, 0f), 0.6f, 0.75f), Is.False);
        }

        [Test]
        public void KeepInside_TurnsBackAcrossTheCentreWhenMomentumWouldCarryUsOut()
        {
            Vector2 position = Centre + new Vector2(5f, 0f);
            Vector2 desired = Centre + new Vector2(0f, 40f);
            Vector2 spot = HillGeometry.KeepInside(Centre, Radius, position, new Vector2(12f, 0f), 0.6f, 0.75f, desired);
            Assert.That(spot.x, Is.LessThan(Centre.x), "aim against the outward drift");
            Assert.That(Vector2.Distance(spot, Centre), Is.LessThan(Radius * 0.75f));
        }

        [Test]
        public void KeepInside_NeverReturnsAPointOutsideTheShare()
        {
            for (int i = 0; i < 64; i++)
            {
                float angle = i * 0.37f;
                Vector2 position = Centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 9);
                Vector2 velocity = new Vector2(Mathf.Sin(angle * 3f), Mathf.Cos(angle * 2f)) * (i % 15);
                Vector2 desired = Centre + new Vector2(Mathf.Cos(-angle), Mathf.Sin(-angle)) * (i * 2f);
                Vector2 spot = HillGeometry.KeepInside(Centre, Radius, position, velocity, 0.6f, 0.75f, desired);
                Assert.That(Vector2.Distance(spot, Centre), Is.LessThanOrEqualTo(Radius * 0.75f + 1e-4f), $"case {i}");
            }
        }

        [Test]
        public void StagingSpot_SitsOnTheRingOutsideTheEdgeOnOurSide()
        {
            Vector2 position = Centre + new Vector2(-30f, 0f);
            Vector2 spot = HillGeometry.StagingSpot(Centre, Radius, 9f, position, 0f);
            Assert.That(Vector2.Distance(spot, Centre), Is.EqualTo(Radius + 9f).Within(1e-4f));
            Assert.That(spot.x, Is.LessThan(Centre.x));
            Assert.That(spot.y, Is.EqualTo(Centre.y).Within(1e-4f));
        }

        [Test]
        public void ShouldStage_WhenCrowdedOrTwoAlliesIn_NeverFromInside()
        {
            Assert.That(HillGeometry.ShouldStage(false, 0, 1, 2, 2), Is.False, "one rival: go contest it");
            Assert.That(HillGeometry.ShouldStage(false, 0, 2, 2, 2), Is.True, "crowded with rivals");
            Assert.That(HillGeometry.ShouldStage(false, 1, 1, 2, 2), Is.False, "one ally in: join them");
            Assert.That(HillGeometry.ShouldStage(false, 2, 0, 2, 2), Is.True, "two allies in: don't send the whole team");
            Assert.That(HillGeometry.ShouldStage(true, 3, 3, 2, 2), Is.False, "already inside: stay");
            Assert.That(HillGeometry.ShouldStage(false, 0, 0, 0, 0), Is.False, "empty hill: never wait outside");
        }
    }
}
