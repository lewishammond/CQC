using CQC.Game.UI.Match.Minimap;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Splitscreen.Tests
{
    public sealed class MinimapLayoutTests
    {
        [TestCase(0, false, MinimapPlacement.Hidden)]
        [TestCase(1, false, MinimapPlacement.Corner)]
        [TestCase(1, true, MinimapPlacement.Corner)]
        [TestCase(2, false, MinimapPlacement.Centre)]
        [TestCase(3, false, MinimapPlacement.EmptySlot)]
        [TestCase(3, true, MinimapPlacement.Centre)]
        [TestCase(4, false, MinimapPlacement.Centre)]
        public void PlacementFollowsPlayerCountAndSetting(int players, bool centreThree, MinimapPlacement expected)
        {
            Assert.AreEqual(expected, MinimapLayout.PlacementFor(players, centreThree));
        }

        [Test]
        public void ThreePlayerEmptySlotIsBottomRightQuarter()
        {
            Assert.IsTrue(SplitscreenController.TryGetEmptySlotViewport(3, out Rect slot));
            Assert.AreEqual(new Rect(0.5f, 0f, 0.5f, 0.5f), slot);
        }

        [Test]
        public void WorldToMapScalesByArenaAndClampsToRim()
        {
            Vector2 centre = new(10f, -5f);
            Assert.AreEqual(new Vector2(0.5f, 0f), MinimapLayout.WorldToMap(new Vector2(15f, -5f), centre, 10f));
            Assert.AreEqual(1f, MinimapLayout.WorldToMap(new Vector2(100f, 100f), centre, 10f).magnitude, 1e-5f);
        }
    }
}
