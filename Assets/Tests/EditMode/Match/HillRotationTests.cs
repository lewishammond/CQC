using CQC.Game.Props.Hill;
using NUnit.Framework;

namespace CQC.Game.Match.Tests
{
    /// <summary>Hill selection logic (<see cref="HillCycle"/>, which <see cref="HillRotation"/> runs over the level's hills).</summary>
    public sealed class HillRotationTests
    {
        private static readonly int[] FourHills = { 3, 1, 2, 0 };

        private static HillCycle Cycle(HillSelection selection, float moveAfter = 25f, float delay = 5f)
        {
            var cycle = new HillCycle();
            cycle.Configure(selection, moveAfter, delay);
            return cycle;
        }

        [Test]
        public void Fixed_PicksTheLowestIndex_AndNeverMoves()
        {
            HillCycle cycle = Cycle(HillSelection.Fixed, delay: 0f);

            HillCycleChange change = cycle.Begin(FourHills, new System.Random(7));

            Assert.That(cycle.CurrentIndex, Is.EqualTo(0));
            Assert.That(change, Is.EqualTo(HillCycleChange.Activated | HillCycleChange.Live));
            Assert.That(cycle.CanMove, Is.False);
            Assert.That(cycle.LifeLeft01, Is.EqualTo(-1f), "No life arc on a Fixed hill.");
            for (int i = 0; i < 100; i++)
                Assert.That(cycle.Step(1f, 1f), Is.EqualTo(HillCycleChange.None));
            Assert.That(cycle.CurrentIndex, Is.EqualTo(0));
        }

        [Test]
        public void NewHill_IsPendingForTheActivationDelay_ThenGoesLive()
        {
            HillCycle cycle = Cycle(HillSelection.Fixed, delay: 5f);

            Assert.That(cycle.Begin(FourHills), Is.EqualTo(HillCycleChange.Activated));
            Assert.That(cycle.IsPending, Is.True);
            Assert.That(cycle.Step(2.5f, 0f), Is.EqualTo(HillCycleChange.None));
            Assert.That(cycle.ActivationProgress, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(cycle.ActivationRemaining, Is.EqualTo(2.5f).Within(1e-4f));

            Assert.That(cycle.Step(2.5f, 0f), Is.EqualTo(HillCycleChange.Live));
            Assert.That(cycle.IsLive, Is.True);
            Assert.That(cycle.ActivationProgress, Is.EqualTo(1f));
        }

        [Test]
        public void HeldTime_WhilePending_DoesNotCountTowardsMoving()
        {
            HillCycle cycle = Cycle(HillSelection.Random, moveAfter: 10f, delay: 5f);
            cycle.Begin(FourHills, new System.Random(1));

            cycle.Step(4f, 4f);
            Assert.That(cycle.HeldSeconds, Is.Zero);
        }

        [Test]
        public void Random_MovesAfterNHeldSeconds_NotAfterNSeconds()
        {
            HillCycle cycle = Cycle(HillSelection.Random, moveAfter: 10f, delay: 0f);
            cycle.Begin(FourHills, new System.Random(3));
            int first = cycle.CurrentIndex;

            // Twenty seconds go by, but only nine of them held: no move.
            for (int i = 0; i < 20; i++)
                Assert.That(cycle.Step(1f, i < 9 ? 1f : 0f), Is.EqualTo(HillCycleChange.None));
            Assert.That(cycle.LifeLeft01, Is.EqualTo(0.1f).Within(1e-4f));

            HillCycleChange change = cycle.Step(1f, 1f);

            Assert.That(change & HillCycleChange.Moved, Is.EqualTo(HillCycleChange.Moved));
            Assert.That(change & HillCycleChange.Activated, Is.EqualTo(HillCycleChange.Activated));
            Assert.That(cycle.PreviousIndex, Is.EqualTo(first));
            Assert.That(cycle.CurrentIndex, Is.Not.EqualTo(first));
            Assert.That(cycle.HeldSeconds, Is.Zero, "The new hill starts with a full life.");
        }

        [Test]
        public void Random_NeverPicksTheSameHillTwiceInARow()
        {
            HillCycle cycle = Cycle(HillSelection.Random, moveAfter: 1f, delay: 0f);
            cycle.Begin(FourHills, new System.Random(42));
            var visited = new System.Collections.Generic.HashSet<int> { cycle.CurrentIndex };

            for (int i = 0; i < 200; i++)
            {
                int before = cycle.CurrentIndex;
                cycle.Step(1f, 1f);
                Assert.That(cycle.CurrentIndex, Is.Not.EqualTo(before), $"Move {i} picked the same hill again.");
                visited.Add(cycle.CurrentIndex);
            }

            Assert.That(visited.Count, Is.EqualTo(4), "Every hill comes up eventually.");
        }

        [Test]
        public void Random_WithOneHill_StaysPut()
        {
            HillCycle cycle = Cycle(HillSelection.Random, moveAfter: 1f, delay: 0f);
            cycle.Begin(new[] { 5 });

            for (int i = 0; i < 10; i++)
                Assert.That(cycle.Step(1f, 1f), Is.EqualTo(HillCycleChange.None));
            Assert.That(cycle.CurrentIndex, Is.EqualTo(5));
            Assert.That(cycle.LifeLeft01, Is.EqualTo(-1f));
        }

        [Test]
        public void NoHills_PicksNothing()
        {
            HillCycle cycle = Cycle(HillSelection.Random);

            Assert.That(cycle.Begin(System.Array.Empty<int>()), Is.EqualTo(HillCycleChange.None));
            Assert.That(cycle.HasHill, Is.False);
            Assert.That(cycle.Step(1f, 1f), Is.EqualTo(HillCycleChange.None));
        }
    }
}
