using CQC.Game.UI.MatchIntro;
using NUnit.Framework;

namespace CQC.Game.Match.Tests
{
    public sealed class TextRollTests
    {
        [Test]
        public void Settled_ReturnsTarget()
        {
            var roll = new TextRoll("POO");

            Assert.That(roll.Evaluate(1f), Is.EqualTo("POO"));
        }

        [Test]
        public void EveryFrame_KeepsTargetLength()
        {
            var roll = new TextRoll("DEATHMATCH");

            for (float t = 0f; t <= 1f; t += 0.02f)
                Assert.That(roll.Evaluate(t).Length, Is.EqualTo(10));
        }

        [Test]
        public void LettersSettleLeftToRight()
        {
            var roll = new TextRoll("ACE");

            // Partway through, an earlier letter is never still rolling while a later one has settled.
            for (float t = 0f; t <= 1f; t += 0.02f)
            {
                string frame = roll.Evaluate(t);
                for (int i = 1; i < frame.Length; i++)
                {
                    if (frame[i] == "ACE"[i] && frame[i - 1] != "ACE"[i - 1])
                        Assert.Fail($"Letter {i} settled before letter {i - 1} at t={t}: '{frame}'");
                }
            }
        }

        [Test]
        public void NonDrumCharacters_ShowAsIs()
        {
            var roll = new TextRoll("GO!");

            Assert.That(roll.Evaluate(0.5f)[2], Is.EqualTo('!'));
        }

        [Test]
        public void SameProgress_ReturnsSameInstance_NoPerFrameAllocation()
        {
            var roll = new TextRoll("POO");

            Assert.That(roll.Evaluate(0.42f), Is.SameAs(roll.Evaluate(0.42f)));
        }

        [Test]
        public void EmptyText_IsSafe()
        {
            var roll = new TextRoll(null);

            Assert.That(roll.Evaluate(0.5f), Is.Empty);
            Assert.That(roll.Evaluate(1f), Is.Empty);
        }
    }
}
