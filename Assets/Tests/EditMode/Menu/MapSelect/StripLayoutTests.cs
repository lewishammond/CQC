using NUnit.Framework;

namespace CQC.Game.Menu.MapSelect.Tests
{
    public class StripLayoutTests
    {
        // 10 items of 100 wide with 10 spacing and 20 padding each side: content is 1130 wide.
        private const int Count = 10;
        private const float Item = 100f;
        private const float Spacing = 10f;
        private const float Padding = 20f;
        private const float Viewport = 500f;

        private static float Offset(int index, int count = Count, float viewport = Viewport) =>
            StripLayout.CenteredOffset(index, count, Item, Spacing, Padding, Padding, viewport);

        [Test]
        public void CenteredOffset_CentresAMiddleItemInTheViewport()
        {
            float offset = Offset(5);
            float itemCentre = Padding + 5 * (Item + Spacing) + Item * 0.5f;

            Assert.That(offset + itemCentre, Is.EqualTo(Viewport * 0.5f).Within(0.001f));
        }

        [Test]
        public void CenteredOffset_ClampsAtTheStart()
        {
            Assert.That(Offset(0), Is.EqualTo(0f));
            Assert.That(Offset(1), Is.EqualTo(0f));
        }

        [Test]
        public void CenteredOffset_ClampsAtTheEnd()
        {
            float contentWidth = 2 * Padding + Count * Item + (Count - 1) * Spacing;

            Assert.That(Offset(Count - 1), Is.EqualTo(Viewport - contentWidth).Within(0.001f));
            Assert.That(Offset(Count - 2), Is.EqualTo(Viewport - contentWidth).Within(0.001f));
        }

        [Test]
        public void CenteredOffset_ContentThatFitsStaysLeftAligned()
        {
            Assert.That(Offset(2, 3), Is.EqualTo(0f));
        }

        [Test]
        public void CenteredOffset_HandlesSingleAndEmptyStrips()
        {
            Assert.That(Offset(0, 1), Is.EqualTo(0f));
            Assert.That(Offset(0, 0), Is.EqualTo(0f));
        }

        [Test]
        public void CenteredOffset_OutOfRangeIndexIsClamped()
        {
            Assert.That(Offset(99), Is.EqualTo(Offset(Count - 1)));
            Assert.That(Offset(-5), Is.EqualTo(Offset(0)));
        }
    }
}
