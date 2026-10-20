using NUnit.Framework;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class UtilityCombinerTests
    {
        private static WeightedScore[] Mixed() => new WeightedScore[] { new(0.8f, 1f), new(0.5f, 1f) };

        [Test]
        public void Multiply_ZeroInputVetoes()
        {
            var combiner = new MultiplyCompensatedCombiner();
            Assert.That(combiner.Combine(new WeightedScore[] { new(0.9f, 1f), new(0f, 1f) }), Is.EqualTo(0f));
        }

        [Test]
        public void Multiply_CompensatesForInputCount()
        {
            var combiner = new MultiplyCompensatedCombiner();
            float raw = 0.8f * 0.5f;
            float combined = combiner.Combine(Mixed());
            Assert.That(combined, Is.GreaterThan(raw), "Two inputs are compensated upwards.");
            Assert.That(combined, Is.EqualTo(raw + (1f - raw) * 0.5f * raw).Within(1e-5f));
        }

        [Test]
        public void Multiply_WeightActsAsImportance()
        {
            var combiner = new MultiplyCompensatedCombiner();
            float normal = combiner.Combine(new WeightedScore[] { new(0.5f, 1f) });
            float important = combiner.Combine(new WeightedScore[] { new(0.5f, 2f) });
            float ignored = combiner.Combine(new WeightedScore[] { new(0.9f, 1f), new(0f, 0f) });
            Assert.That(important, Is.LessThan(normal), "A heavier low input pulls the score down harder.");
            Assert.That(ignored, Is.EqualTo(0.9f).Within(1e-5f), "Weight 0 removes the input.");
        }

        [Test]
        public void WeightedAverage_And_Min()
        {
            Assert.That(new WeightedAverageCombiner().Combine(new WeightedScore[] { new(1f, 3f), new(0f, 1f) }),
                Is.EqualTo(0.75f).Within(1e-5f));
            Assert.That(new MinCombiner().Combine(Mixed()), Is.EqualTo(0.5f));
        }

        [Test]
        public void NoInputs_ScoresOne()
        {
            Assert.That(new MultiplyCompensatedCombiner().Combine(new WeightedScore[0]), Is.EqualTo(1f));
            Assert.That(new WeightedAverageCombiner().Combine(new WeightedScore[0]), Is.EqualTo(1f));
        }
    }
}
