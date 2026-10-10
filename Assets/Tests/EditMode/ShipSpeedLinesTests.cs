using CQC.Game.Utils.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    public class ShipSpeedLinesTests
    {
        [Test]
        public void HeadingToDirection_PointsAlongHeading()
        {
            var right = SpeedLinesMath.HeadingToDirection(0f);
            var up = SpeedLinesMath.HeadingToDirection(90f);

            Assert.AreEqual(1f, right.x, 1e-4f);
            Assert.AreEqual(0f, right.y, 1e-4f);
            Assert.AreEqual(0f, up.x, 1e-4f);
            Assert.AreEqual(1f, up.y, 1e-4f);
        }

        [Test]
        public void SmoothDirection_EasesTowardsTargetAndStaysUnitLength()
        {
            var eased = SpeedLinesMath.SmoothDirection(Vector2.right, Vector2.up, 0.25f, 0.016f);

            Assert.AreEqual(1f, eased.magnitude, 1e-4f);
            Assert.Greater(eased.y, 0f);
            Assert.Greater(eased.x, eased.y);
            Assert.AreEqual(Vector2.up, SpeedLinesMath.SmoothDirection(Vector2.right, Vector2.up, 0f, 0.016f));
        }

        [Test]
        public void CompensatedSpeed_KeepsOnScreenSpeedWhenClockSlows()
        {
            Assert.AreEqual(1f, SpeedLinesMath.CompensatedSpeed(1f, 0.5f, 3f) * 0.5f, 1e-4f);
            Assert.AreEqual(3f, SpeedLinesMath.CompensatedSpeed(0f, 0f, 3f), 1e-4f);
        }

        [Test]
        public void SpeedScaleForLength_FastestParticleAtMaxSpeed_HasMaxLength()
        {
            float scale = SpeedLinesMath.SpeedScaleForLength(3f, 12f);
            float fastest = 12f * 1.25f;

            float length = SpeedLinesMath.k_ParticleSize * (SpeedLinesMath.k_DotScale + fastest * fastest * scale);

            Assert.AreEqual(3f, length, 1e-4f);
        }

        [Test]
        public void ViewHalfExtent_MatchesViewSidesAndDiagonal()
        {
            Assert.AreEqual(16f, SpeedLinesMath.ViewHalfExtent(Vector2.right, 16f, 9f), 1e-4f);
            Assert.AreEqual(9f, SpeedLinesMath.ViewHalfExtent(Vector2.down, 16f, 9f), 1e-4f);
            Assert.AreEqual((16f + 9f) * Mathf.Sqrt(0.5f), SpeedLinesMath.ViewHalfExtent(new Vector2(1f, 1f).normalized, 16f, 9f), 1e-4f);
        }

        [Test]
        public void SpawnBandLength_WholeViewAtRest_FrontEdgeWhenLinesCrossTheView()
        {
            Assert.AreEqual(40f, SpeedLinesMath.SpawnBandLength(40f, 0f), 1e-4f);
            Assert.AreEqual(25f, SpeedLinesMath.SpawnBandLength(40f, 15f), 1e-4f);
            Assert.AreEqual(0f, SpeedLinesMath.SpawnBandLength(40f, 60f), 1e-4f);
        }

        [Test]
        public void ShouldRender_OnlyOwnerGameCameraDraws()
        {
            var ownerObject = new GameObject("Owner", typeof(Camera));
            var otherObject = new GameObject("Other", typeof(Camera));
            try
            {
                var owner = ownerObject.GetComponent<Camera>();
                var other = otherObject.GetComponent<Camera>();

                Assert.IsTrue(CameraExclusiveRenderer.ShouldRender(owner, owner));
                Assert.IsFalse(CameraExclusiveRenderer.ShouldRender(other, owner));
                Assert.IsFalse(CameraExclusiveRenderer.ShouldRender(owner, null));
            }
            finally
            {
                Object.DestroyImmediate(ownerObject);
                Object.DestroyImmediate(otherObject);
            }
        }
    }
}
