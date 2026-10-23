using NUnit.Framework;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Scoring;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class ScoreOperationTests
    {
        private static UtilityInput Fixed(float value) => new UtilityInput(new FakeValueProvider(value));

        [TestCase(ScoreOperationKind.Min, 0.2f)]
        [TestCase(ScoreOperationKind.Max, 0.8f)]
        [TestCase(ScoreOperationKind.Mean, 0.5f)]
        public void Operation_MergesInputScores(ScoreOperationKind kind, float expected)
        {
            var operation = new ScoreOperation(kind, new[] { Fixed(0.2f), Fixed(0.8f), Fixed(0.5f) });
            Assert.That(operation.GetValue(null), Is.EqualTo(expected).Within(1e-5f));
        }

        [Test]
        public void Operation_WithNoInputs_ScoresZero()
        {
            Assert.That(new ScoreOperation(ScoreOperationKind.Max, null).GetValue(null), Is.EqualTo(0f));
        }

        [Test]
        public void UtilityTrace_RecordsInputsInsideOperations()
        {
            var inner = new UtilityInput(new ScoreOperation(ScoreOperationKind.Max, new[] { Fixed(0.1f), Fixed(0.6f) }));
            var outer = new UtilityInput(new ScoreOperation(ScoreOperationKind.Min, new[] { inner, Fixed(0.9f) }));
            var utility = new TestUtility();
            utility.Configure("Nested", new[] { outer }, null);

            UtilityScoreTrace trace = UtilityScoreTrace.For(utility);
            Assert.That(trace.NestedCapacity, Is.EqualTo(4), "Max, its two inputs, and 0.9.");
            utility.Evaluate(null, trace);

            // Depth first: Max, 0.1, 0.6, then 0.9.
            Assert.That(trace.Nested(0).Score, Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(trace.Nested(1).Raw, Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(trace.Nested(2).Raw, Is.EqualTo(0.6f).Within(1e-5f));
            Assert.That(trace.Nested(3).Raw, Is.EqualTo(0.9f).Within(1e-5f));
            Assert.That(trace.Input(0).Score, Is.EqualTo(0.6f).Within(1e-5f));
        }

        [Test]
        public void Operations_Nest()
        {
            var inner = new UtilityInput(new ScoreOperation(ScoreOperationKind.Max, new[] { Fixed(0.1f), Fixed(0.6f) }));
            var outer = new ScoreOperation(ScoreOperationKind.Min, new[] { inner, Fixed(0.9f) });
            Assert.That(outer.GetValue(null), Is.EqualTo(0.6f).Within(1e-5f));
        }
    }
}
