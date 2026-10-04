using NUnit.Framework;

namespace CQC.Game.Playlists.Tests
{
    public sealed class PlayerRangeTests
    {
        [Test]
        public void Intersect_KeepsSharedCounts()
        {
            var range = new PlayerRange(1, 3).Intersect(new PlayerRange(2, 4));

            Assert.That(range, Is.EqualTo(new PlayerRange(2, 3)));
        }

        [Test]
        public void Intersect_OfDisjointRanges_IsEmpty()
        {
            var range = new PlayerRange(1, 1).Intersect(new PlayerRange(2, 4));

            Assert.That(range.IsEmpty, Is.True);
            Assert.That(range.Contains(1), Is.False);
            Assert.That(range, Is.EqualTo(PlayerRange.Empty));
        }

        [Test]
        public void Encapsulate_IgnoresEmptySide()
        {
            Assert.That(PlayerRange.Empty.Encapsulate(new PlayerRange(2, 3)), Is.EqualTo(new PlayerRange(2, 3)));
            Assert.That(new PlayerRange(1, 1).Encapsulate(new PlayerRange(3, 4)), Is.EqualTo(new PlayerRange(1, 4)));
        }

        [TestCase(2, 2, "2")]
        [TestCase(1, 4, "1-4")]
        [TestCase(3, 1, "-")]
        public void ToString_ShowsSingleCountRangeOrDash(int min, int max, string expected)
        {
            Assert.That(new PlayerRange(min, max).ToString(), Is.EqualTo(expected));
        }
    }
}
