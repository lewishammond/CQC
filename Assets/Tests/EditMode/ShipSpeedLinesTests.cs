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
        public void TryIntersectPlaneZ_HitsPlaneInFront_RejectsParallelAndBehind()
        {
            Assert.IsTrue(SpeedLinesMath.TryIntersectPlaneZ(new Ray(new Vector3(1f, 2f, -10f), new Vector3(0.5f, 0f, 1f)), 0f, out var hit));
            Assert.AreEqual(6f, hit.x, 1e-4f);
            Assert.AreEqual(2f, hit.y, 1e-4f);

            Assert.IsFalse(SpeedLinesMath.TryIntersectPlaneZ(new Ray(new Vector3(0f, 0f, -10f), Vector3.right), 0f, out _));
            Assert.IsFalse(SpeedLinesMath.TryIntersectPlaneZ(new Ray(new Vector3(0f, 0f, -10f), Vector3.back), 0f, out _));
        }

        [Test]
        public void ViewSpanFromCorners_ViewAheadOfShip_OffsetsCentreAndCoversWholeView()
        {
            // A 30 x 16 view whose centre sits 4 units above the ship, travelling up.
            SpeedLinesMath.ViewSpanFromCorners(Vector2.zero, Vector2.up,
                new Vector2(-15f, -4f), new Vector2(15f, -4f), new Vector2(-15f, 12f), new Vector2(15f, 12f),
                out float centreOffset, out float halfLength, out float halfWidth);

            Assert.AreEqual(4f, centreOffset, 1e-4f);
            Assert.AreEqual(8f, halfLength, 1e-4f);
            Assert.AreEqual(15f, halfWidth, 1e-4f);
        }

        [Test]
        public void ViewSpanFromCorners_ViewBesideTravelAxis_HalfWidthReachesFurthestSide()
        {
            // Travelling right with the view shifted up: the spawn line is centred on the travel axis, so it must
            // reach the far (top) edge.
            SpeedLinesMath.ViewSpanFromCorners(Vector2.zero, Vector2.right,
                new Vector2(-10f, -2f), new Vector2(10f, -2f), new Vector2(-10f, 6f), new Vector2(10f, 6f),
                out float centreOffset, out float halfLength, out float halfWidth);

            Assert.AreEqual(0f, centreOffset, 1e-4f);
            Assert.AreEqual(10f, halfLength, 1e-4f);
            Assert.AreEqual(6f, halfWidth, 1e-4f);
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
