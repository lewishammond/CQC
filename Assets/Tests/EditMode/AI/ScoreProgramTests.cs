using NUnit.Framework;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class ScoreProgramTests
    {
        private sealed class Scores : IUtilityScoreSource
        {
            private readonly float[] m_Values;
            public Scores(params float[] values) => m_Values = values;
            public float GetUtilityScore(int utilityIndex) => m_Values[utilityIndex];
        }

        private static float Run(Scores scores, params ScoreOp[] ops) => new ScoreProgram(ops).Evaluate(scores);

        [Test]
        public void EmptyProgram_IsDirect()
        {
            Assert.That(new ScoreProgram().IsEmpty, Is.True);
        }

        [TestCase(ScoreOpCode.Add, 0.6f, 0.2f, 0.8f)]
        [TestCase(ScoreOpCode.Subtract, 0.6f, 0.2f, 0.4f)]
        [TestCase(ScoreOpCode.Multiply, 0.6f, 0.5f, 0.3f)]
        [TestCase(ScoreOpCode.Divide, 0.6f, 0.5f, 1.2f)]
        [TestCase(ScoreOpCode.Divide, 0.6f, 0f, 0f)]
        [TestCase(ScoreOpCode.Min, 0.6f, 0.2f, 0.2f)]
        [TestCase(ScoreOpCode.Max, 0.6f, 0.2f, 0.6f)]
        [TestCase(ScoreOpCode.Power, 0.5f, 2f, 0.25f)]
        public void BinaryOps(ScoreOpCode code, float a, float b, float expected)
        {
            float result = Run(new Scores(a), ScoreOp.Utility(0), ScoreOp.Constant(b), ScoreOp.Op(code));
            Assert.That(result, Is.EqualTo(expected).Within(1e-5f));
        }

        [Test]
        public void UnaryOps()
        {
            var scores = new Scores(0.25f, 1.5f);
            Assert.That(Run(scores, ScoreOp.Utility(0), ScoreOp.Op(ScoreOpCode.Invert)), Is.EqualTo(0.75f).Within(1e-5f));
            Assert.That(Run(scores, ScoreOp.Utility(0), ScoreOp.Op(ScoreOpCode.Negate)), Is.EqualTo(-0.25f).Within(1e-5f));
            Assert.That(Run(scores, ScoreOp.Utility(1), ScoreOp.Op(ScoreOpCode.Clamp01)), Is.EqualTo(1f));
            Assert.That(Run(scores, ScoreOp.Utility(0), ScoreOp.Remap(0f, 0.5f, 0f, 10f)), Is.EqualTo(5f).Within(1e-5f));
            var curved = new ScoreProgram(new[] { ScoreOp.Utility(0), ScoreOp.Curve(0) }, new IResponseCurve[] { new LinearCurve { Invert = true } });
            Assert.That(curved.Evaluate(scores), Is.EqualTo(0.75f).Within(1e-5f));
        }

        [Test]
        public void ModifierFromAnotherUtility()
        {
            // Attack (0.8) x (1 - Flee (0.25)).
            float result = Run(new Scores(0.8f, 0.25f), ScoreOp.Utility(0), ScoreOp.Utility(1), ScoreOp.Op(ScoreOpCode.Invert),
                ScoreOp.Op(ScoreOpCode.Multiply));
            Assert.That(result, Is.EqualTo(0.6f).Within(1e-5f));
        }

        [Test]
        public void MalformedPrograms_ReturnZero()
        {
            Assert.That(Run(new Scores(1f), ScoreOp.Op(ScoreOpCode.Add)), Is.EqualTo(0f), "Stack underflow.");
            Assert.That(Run(new Scores(1f), ScoreOp.Utility(0), ScoreOp.Utility(0)), Is.EqualTo(0f), "Leftover values.");

            var overflow = new ScoreOp[ScoreProgram.MaxStack + 1];
            for (int i = 0; i < overflow.Length; i++)
                overflow[i] = ScoreOp.Constant(1f);
            Assert.That(Run(new Scores(), overflow), Is.EqualTo(0f), "Stack overflow.");
        }
    }
}
