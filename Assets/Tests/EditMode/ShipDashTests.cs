using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    public class ShipDashTests
    {
        [Test]
        public void SideFollowsStickLeanRelativeToFacing()
        {
            for (float heading = 0f; heading < 360f; heading += 45f)
            {
                Vector2 right = ShipMovement.DashRight(heading);
                Assert.AreEqual(0f, Vector2.Dot(right, ShipFlightModel.Forward(heading)), 1e-4f);
                Assert.AreEqual(1, ShipMovement.DashSide(heading, right, -1));
                Assert.AreEqual(-1, ShipMovement.DashSide(heading, -right, 1));
            }
        }

        [Test]
        public void StickWithoutSidewaysLeanRepeatsLastSide()
        {
            Vector2 forward = ShipFlightModel.Forward(30f);
            Assert.AreEqual(-1, ShipMovement.DashSide(30f, forward, -1));
            Assert.AreEqual(1, ShipMovement.DashSide(30f, Vector2.zero, 1));
            Assert.AreEqual(-1, ShipMovement.DashSide(30f, -forward, -1));
        }
    }
}
