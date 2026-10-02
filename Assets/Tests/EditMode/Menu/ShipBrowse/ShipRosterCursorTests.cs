using CQC.Game.ShipDefinition;
using NUnit.Framework;

namespace CQC.Game.Menu.PlayerJoin.ShipBrowse.Tests
{
    public class ShipRosterCursorTests
    {
        [TestCase(0, 3, 0)]
        [TestCase(3, 3, 0)]
        [TestCase(4, 3, 1)]
        [TestCase(-1, 3, 2)]
        [TestCase(-4, 3, 2)]
        [TestCase(5, 0, 0)]
        public void WrapKeepsIndexInsideRoster(int index, int count, int expected)
        {
            Assert.AreEqual(expected, ShipRoster.Wrap(index, count));
        }

        [Test]
        public void NextFromLastShipWrapsToFirst()
        {
            var cursor = new ShipRosterCursor(3, 2);

            Assert.AreEqual(0, cursor.Next().Index);
        }

        [Test]
        public void PrevFromFirstShipWrapsToLast()
        {
            var cursor = new ShipRosterCursor(3, 0);

            Assert.AreEqual(2, cursor.Prev().Index);
        }

        [Test]
        public void NeighbourIndicesWrapAroundBothEnds()
        {
            var first = new ShipRosterCursor(4, 0);
            var last = new ShipRosterCursor(4, 3);

            Assert.AreEqual(3, first.PrevIndex);
            Assert.AreEqual(1, first.NextIndex);
            Assert.AreEqual(2, last.PrevIndex);
            Assert.AreEqual(0, last.NextIndex);
        }

        [Test]
        public void SingleShipRosterIsItsOwnNeighbour()
        {
            var cursor = new ShipRosterCursor(1);

            Assert.AreEqual(0, cursor.PrevIndex);
            Assert.AreEqual(0, cursor.NextIndex);
            Assert.AreEqual(0, cursor.Next().Index);
        }

        [Test]
        public void EmptyRosterCursorStaysAtZero()
        {
            var cursor = new ShipRosterCursor(0);

            Assert.AreEqual(0, cursor.Next().Index);
            Assert.AreEqual(0, cursor.Prev().Index);
        }
    }
}
