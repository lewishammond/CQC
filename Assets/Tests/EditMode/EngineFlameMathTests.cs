using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    public class EngineFlameMathTests
    {
        [Test]
        public void ClampThrottle_ClampsToZeroOneRange()
        {
            Assert.AreEqual(0f, EngineFlameMath.ClampThrottle(-1f));
            Assert.AreEqual(1f, EngineFlameMath.ClampThrottle(2f));
            Assert.AreEqual(0.5f, EngineFlameMath.ClampThrottle(0.5f));
        }

        [Test]
        public void SmoothThrottle_ZeroResponse_SnapsImmediatelyToTarget()
        {
            float result = EngineFlameMath.SmoothThrottle(0f, 1f, 0f, 0.1f);

            Assert.AreEqual(1f, result);
        }

        [Test]
        public void SmoothThrottle_PositiveResponse_MovesTowardTargetWithoutOvershoot()
        {
            float result = EngineFlameMath.SmoothThrottle(0f, 1f, 12f, 0.016f);

            Assert.Greater(result, 0f);
            Assert.Less(result, 1f);
        }

        [Test]
        public void SupportThrottle_FiresWhenPushAlignsWithDemand_AndNotAgainstIt()
        {
            float along = EngineFlameMath.SupportThrottle(Vector2.right, Vector2.zero, Vector2.right * 0.8f, 0f, true, false);
            float against = EngineFlameMath.SupportThrottle(Vector2.left, Vector2.zero, Vector2.right * 0.8f, 0f, true, false);

            Assert.AreEqual(0.8f, along, 0.0001f);
            Assert.AreEqual(0f, against);
        }

        [Test]
        public void SupportThrottle_NoseThrusterPushingLeft_FiresForCounterClockwiseSpinOnly()
        {
            // Nose ahead of the centre of mass pushed left turns the ship counter-clockwise.
            var noseArm = new Vector2(0f, 0.5f);

            float ccw = EngineFlameMath.SupportThrottle(Vector2.left, noseArm, Vector2.zero, 0.6f, false, true);
            float cw = EngineFlameMath.SupportThrottle(Vector2.left, noseArm, Vector2.zero, -0.6f, false, true);

            Assert.AreEqual(0.6f, ccw, 0.0001f);
            Assert.AreEqual(0f, cw);
        }

        [Test]
        public void SupportThrottle_IgnoresDemandsItIsNotRoutedTo()
        {
            var noseArm = new Vector2(0f, 0.5f);

            Assert.AreEqual(0f, EngineFlameMath.SupportThrottle(Vector2.left, noseArm, Vector2.left, 1f, false, false));
            Assert.AreEqual(0f, EngineFlameMath.SupportThrottle(Vector2.left, Vector2.zero, Vector2.zero, 1f, false, true),
                "A thruster through the centre of mass has no torque to turn with.");
        }

        [Test]
        public void PixelsToUnits_ConvertsUsingPixelsPerUnit()
        {
            float units = EngineFlameMath.PixelsToUnits(50f, 100f);

            Assert.AreEqual(0.5f, units, 0.0001f);
        }

        [Test]
        public void PixelsToUnits_ZeroOrNegativePixelsPerUnit_ReturnsZero()
        {
            Assert.AreEqual(0f, EngineFlameMath.PixelsToUnits(50f, 0f));
            Assert.AreEqual(0f, EngineFlameMath.PixelsToUnits(50f, -10f));
        }

        [Test]
        public void Lerp01ByThrottle_InterpolatesBetweenIdleAndMax()
        {
            Assert.AreEqual(10f, EngineFlameMath.Lerp01ByThrottle(10f, 50f, 0f), 0.0001f);
            Assert.AreEqual(50f, EngineFlameMath.Lerp01ByThrottle(10f, 50f, 1f), 0.0001f);
            Assert.AreEqual(30f, EngineFlameMath.Lerp01ByThrottle(10f, 50f, 0.5f), 0.0001f);
        }

        [Test]
        public void StreamCentre_SingleStream_IsZero()
        {
            Assert.AreEqual(0f, EngineFlameMath.StreamCentre(0, 1));
        }

        [Test]
        public void StreamCentre_MultipleStreams_SpansMinusOneToOne()
        {
            Assert.AreEqual(-1f, EngineFlameMath.StreamCentre(0, 3), 0.0001f);
            Assert.AreEqual(0f, EngineFlameMath.StreamCentre(1, 3), 0.0001f);
            Assert.AreEqual(1f, EngineFlameMath.StreamCentre(2, 3), 0.0001f);
        }

        [Test]
        public void TaperedLifetime_AtCentre_EqualsBaseLifetime()
        {
            Assert.AreEqual(0.2f, EngineFlameMath.TaperedLifetime(0f, 1.4f, 0.2f), 0.0001f);
        }

        [Test]
        public void TaperedLifetime_TowardsEdge_ShrinksTowardsZero()
        {
            float centre = EngineFlameMath.TaperedLifetime(0f, 1.4f, 0.2f);
            float mid = EngineFlameMath.TaperedLifetime(0.5f, 1.4f, 0.2f);
            float edge = EngineFlameMath.TaperedLifetime(1f, 1.4f, 0.2f);

            Assert.Greater(centre, mid);
            Assert.Greater(mid, edge);
            Assert.Greater(edge, 0f);
        }

        [Test]
        public void SubFrameSpawnPosition_AtStartOfFrame_MatchesPreviousPositionPlusFullVelocityStep()
        {
            var result = EngineFlameMath.SubFrameSpawnPosition(
                Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 2f), 0f, 0.1f);

            Assert.AreEqual(0f, result.x, 0.0001f);
            Assert.AreEqual(0.2f, result.y, 0.0001f);
        }

        [Test]
        public void SubFrameSpawnPosition_AtEndOfFrame_MatchesCurrentPositionExactly()
        {
            var result = EngineFlameMath.SubFrameSpawnPosition(
                Vector2.zero, new Vector2(1f, 0f), new Vector2(0f, 2f), 1f, 0.1f);

            Assert.AreEqual(1f, result.x, 0.0001f);
            Assert.AreEqual(0f, result.y, 0.0001f);
        }
    }
}
