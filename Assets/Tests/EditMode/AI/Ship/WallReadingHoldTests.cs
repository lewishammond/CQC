using CQC.Game.AI.Ship.Implementations;
using NUnit.Framework;

namespace CQC.Game.AI.Ship.Tests
{
    public sealed class WallReadingHoldTests
    {
        private const float NoWall = 20f;

        [Test]
        public void Apply_PassesRealReadingsThrough()
        {
            var memory = new WallReadingHold.Memory();
            Assert.That(WallReadingHold.Apply(3f, NoWall, 1f, memory), Is.EqualTo(3f));
        }

        [Test]
        public void Apply_HoldsTheLastWallBrieflyAfterTheCastClears()
        {
            var memory = new WallReadingHold.Memory();
            WallReadingHold.Apply(3f, NoWall, 1f, memory, 0.5f);
            Assert.That(WallReadingHold.Apply(NoWall, NoWall, 1.3f, memory, 0.5f), Is.EqualTo(3f));
            Assert.That(WallReadingHold.Apply(NoWall, NoWall, 1.6f, memory, 0.5f), Is.EqualTo(NoWall));
        }

        [Test]
        public void Apply_WithNoWallEverSeen_ReadsNoWall()
        {
            var memory = new WallReadingHold.Memory();
            Assert.That(WallReadingHold.Apply(NoWall, NoWall, 0f, memory), Is.EqualTo(NoWall));
        }
    }
}
