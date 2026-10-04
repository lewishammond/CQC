using NUnit.Framework;

namespace CQC.Game.Menu.MapSelect.Tests
{
    public class CarouselIndexTests
    {
        [TestCase(0, 3, 0)]
        [TestCase(2, 3, 2)]
        [TestCase(3, 3, 0)]
        [TestCase(-1, 3, 2)]
        [TestCase(-4, 3, 2)]
        [TestCase(1, 1, 0)]
        [TestCase(-1, 1, 0)]
        public void Wrap_KeepsIndexInRange(int index, int count, int expected)
        {
            Assert.That(CarouselIndex.Wrap(index, count), Is.EqualTo(expected));
        }

        [TestCase(0)]
        [TestCase(-2)]
        public void Wrap_WithNoItems_ReturnsZero(int count)
        {
            Assert.That(CarouselIndex.Wrap(5, count), Is.EqualTo(0));
        }
    }
}
