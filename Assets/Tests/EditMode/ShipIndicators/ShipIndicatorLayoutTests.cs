using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.UI.Player.ShipIndicators.Tests
{
    public sealed class ShipIndicatorLayoutTests
    {
        private const float Tolerance = 1e-3f;
        private static Vector2 WideEdge => new(900f, 500f);

        private static void AssertClose(Vector2 expected, Vector2 actual)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(Tolerance), $"x of {actual}");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(Tolerance), $"y of {actual}");
        }

        [Test]
        public void AroundShip_PlacesArrowOnRingFacingTarget()
        {
            var ship = new Vector2(100f, -50f);
            Vector2 point = ShipIndicatorLayout.AroundShip(ship, ship + new Vector2(0f, 2000f), 110f, WideEdge, out float angle);
            AssertClose(new Vector2(100f, 60f), point);
            Assert.That(angle, Is.EqualTo(90f).Within(Tolerance));
        }

        [Test]
        public void AroundShip_DiagonalTarget_KeepsRadiusAndAngle()
        {
            Vector2 point = ShipIndicatorLayout.AroundShip(Vector2.zero, new Vector2(-3000f, -3000f), 100f, WideEdge, out float angle);
            Assert.That(point.magnitude, Is.EqualTo(100f).Within(Tolerance));
            Assert.That(angle, Is.EqualTo(-135f).Within(Tolerance));
        }

        [Test]
        public void AroundShip_ShipNearViewBorder_ArrowStaysInsideView()
        {
            var ship = new Vector2(880f, 0f);
            Vector2 point = ShipIndicatorLayout.AroundShip(ship, new Vector2(5000f, 0f), 110f, WideEdge, out _);
            AssertClose(new Vector2(900f, 0f), point);
        }

        [Test]
        public void IsInside_RespectsBothAxes()
        {
            Assert.That(ShipIndicatorLayout.IsInside(new Vector2(899f, 499f), WideEdge), Is.True);
            Assert.That(ShipIndicatorLayout.IsInside(new Vector2(901f, 0f), WideEdge), Is.False);
            Assert.That(ShipIndicatorLayout.IsInside(new Vector2(0f, -501f), WideEdge), Is.False);
        }
    }
}
