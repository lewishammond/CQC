using NUnit.Framework;

namespace CQC.Game.Arena.Tests
{
    public sealed class ArenaBoundsTests
    {
        private const int Ship = 1;

        [Test]
        public void Tracker_LeavingStartsCountdown_WithDeadline()
        {
            var tracker = new OutOfBoundsTracker(5f);

            Assert.That(tracker.Tick(Ship, inside: true, 0f, out _), Is.EqualTo(OutOfBoundsChange.None));
            Assert.That(tracker.Tick(Ship, inside: false, 2f, out float deadline), Is.EqualTo(OutOfBoundsChange.Left));
            Assert.That(deadline, Is.EqualTo(7f));
            Assert.That(tracker.Tick(Ship, inside: false, 4f, out deadline), Is.EqualTo(OutOfBoundsChange.None));
            Assert.That(deadline, Is.EqualTo(7f), "the deadline must not move while the ship stays out");
        }

        [Test]
        public void Tracker_ReturningBeforeDeadline_CancelsCountdown()
        {
            var tracker = new OutOfBoundsTracker(5f);
            tracker.Tick(Ship, inside: false, 0f, out _);

            Assert.That(tracker.Tick(Ship, inside: true, 4.9f, out _), Is.EqualTo(OutOfBoundsChange.Returned));
            Assert.That(tracker.IsCountingDown(Ship), Is.False);
            Assert.That(tracker.Tick(Ship, inside: false, 6f, out float deadline), Is.EqualTo(OutOfBoundsChange.Left));
            Assert.That(deadline, Is.EqualTo(11f), "leaving again restarts the full countdown");
        }

        [Test]
        public void Tracker_StayingOutPastDeadline_ExpiresOnce()
        {
            var tracker = new OutOfBoundsTracker(5f);
            tracker.Tick(Ship, inside: false, 0f, out _);

            Assert.That(tracker.Tick(Ship, inside: false, 5f, out _), Is.EqualTo(OutOfBoundsChange.Expired));
            Assert.That(tracker.IsCountingDown(Ship), Is.False);
        }

        [Test]
        public void Tracker_ShipsCountDownIndependently()
        {
            var tracker = new OutOfBoundsTracker(5f);
            tracker.Tick(1, inside: false, 0f, out _);
            tracker.Tick(2, inside: false, 3f, out _);

            Assert.That(tracker.Tick(1, inside: false, 5f, out _), Is.EqualTo(OutOfBoundsChange.Expired));
            Assert.That(tracker.Tick(2, inside: false, 5f, out _), Is.EqualTo(OutOfBoundsChange.None));
        }

        [Test]
        public void Tracker_Forget_DropsCountdown()
        {
            var tracker = new OutOfBoundsTracker(5f);
            tracker.Tick(Ship, inside: false, 0f, out _);

            Assert.That(tracker.Forget(Ship), Is.True);
            Assert.That(tracker.Forget(Ship), Is.False);
            Assert.That(tracker.Tick(Ship, inside: true, 1f, out _), Is.EqualTo(OutOfBoundsChange.None));
        }

        [TestCase(50f, 10f, 10f, 3f)]
        [TestCase(50f, 10f, 1f, 30f)]
        [TestCase(20f, 1f, 2f, 60f)]
        public void BackgroundLocalScale_SpansThreeArenaWidths(float radius, float meshSize, float parentScale, float expected)
        {
            float scale = ArenaBounds.BackgroundLocalScale(radius, meshSize, parentScale);

            Assert.That(scale, Is.EqualTo(expected).Within(1e-4f));
            Assert.That(scale * meshSize * parentScale, Is.EqualTo(radius * 2f * ArenaBounds.BackgroundExtent).Within(1e-3f));
        }
    }
}
