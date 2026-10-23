using CQC.Game.Utils.Timers;
using NUnit.Framework;

namespace CQC.Game.Ship.Tests
{
    public class CountdownTimerTests
    {
        [Test]
        public void DoneFiresOnceAtExpiry()
        {
            var timer = new CountdownTimer();
            var count = 0;
            timer.Done += _ => count++;
            timer.Start(1f);

            timer.Advance(0.5f);
            Assert.That(count, Is.EqualTo(0));

            timer.Advance(0.5f);
            timer.Advance(0.5f);
            Assert.That(count, Is.EqualTo(1));
        }

        [Test]
        public void PauseAndResumeKeepElapsedTime()
        {
            var timer = new CountdownTimer();
            timer.Start(1f);

            timer.Advance(0.4f);
            timer.Pause();
            timer.Advance(5f);
            timer.Resume();
            timer.Advance(0.4f);

            Assert.That(timer.Remaining, Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(timer.IsDone(), Is.False);
        }

        [Test]
        public void RepeatingCarriesOvershootIntoNextCycle()
        {
            var timer = new CountdownTimer(repeating: true);
            var count = 0;
            timer.Done += _ => count++;
            timer.Start(1f);

            timer.Advance(1.25f);

            Assert.That(count, Is.EqualTo(1));
            Assert.That(timer.Remaining, Is.EqualTo(0.75f).Within(1e-5f));
            Assert.That(timer.IsRunning, Is.True);
        }

        [Test]
        public void RepeatingRaisesOneDoneForEachCrossedCycle()
        {
            var timer = new CountdownTimer(repeating: true);
            var count = 0;
            timer.Done += _ => count++;
            timer.Start(1f);

            timer.Advance(2.5f);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(timer.Remaining, Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void IsDoneIsTrueBeforeFirstStart()
        {
            var timer = new CountdownTimer();

            Assert.That(timer.IsDone(), Is.True);
            Assert.That(timer.IsRunning, Is.False);
        }

        [Test]
        public void StartZeroIsDoneAndAdvanceDoesNotFire()
        {
            var timer = new CountdownTimer();
            var count = 0;
            timer.Done += _ => count++;
            timer.Start(0f);

            timer.Advance(1f);

            Assert.That(timer.IsDone(), Is.True);
            Assert.That(count, Is.EqualTo(0));
        }

        [Test]
        public void ProgressRunsFromZeroToOne()
        {
            var timer = new CountdownTimer();
            timer.Start(2f);

            Assert.That(timer.Progress, Is.EqualTo(0f));

            timer.Advance(1f);
            Assert.That(timer.Progress, Is.EqualTo(0.5f).Within(1e-5f));

            timer.Advance(5f);
            Assert.That(timer.Progress, Is.EqualTo(1f));
        }

        [Test]
        public void ResetRewindsCycleAndPauses()
        {
            var timer = new CountdownTimer();
            timer.Start(1f);
            timer.Advance(0.6f);

            timer.Reset();

            Assert.That(timer.Remaining, Is.EqualTo(1f));
            Assert.That(timer.IsRunning, Is.False);
        }

        [Test]
        public void StartWithoutArgumentReusesDuration()
        {
            var timer = new CountdownTimer();
            timer.Start(1f);
            timer.Advance(1f);

            timer.Start();

            Assert.That(timer.Duration, Is.EqualTo(1f));
            Assert.That(timer.Remaining, Is.EqualTo(1f));
            Assert.That(timer.IsDone(), Is.False);
        }
    }
}
