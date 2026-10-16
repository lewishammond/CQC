using CQC.Game.UI.MatchIntro;
using NUnit.Framework;

namespace CQC.Game.Match.Tests
{
    public sealed class MatchIntroTimingTests
    {
        [TestCase(0f, 0f)]
        [TestCase(0.01f, 0.125f)]
        [TestCase(0.125f, 0.125f)]
        [TestCase(0.3f, 0.375f)]
        [TestCase(1.9f, 2f)]
        public void OnGrid_RoundsUpToQuarterBeat(float seconds, float expected)
        {
            Assert.That(MatchIntroTiming.OnGrid(seconds, 0.5f), Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void OnGrid_ResultIsAlwaysOnGrid()
        {
            for (float t = 0f; t < 10f; t += 0.0371f)
                Assert.That(MatchIntroTiming.IsOnGrid(MatchIntroTiming.OnGrid(t, 0.5f), 0.5f), Is.True, $"t={t}");
        }

        [Test]
        public void OnGrid_NeverMovesEarlier()
        {
            for (float t = 0f; t < 10f; t += 0.0371f)
                Assert.That(MatchIntroTiming.OnGrid(t, 0.5f), Is.GreaterThanOrEqualTo(t - 0.0001f), $"t={t}");
        }
    }
}
