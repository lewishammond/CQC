using System.Collections.Generic;
using NUnit.Framework;

namespace CQC.Game.Loading.Tests
{
    public sealed class BotSettingsTests
    {
        // Hands out the given names in order, then nothing.
        private static System.Func<string> Source(params string[] names)
        {
            var queue = new Queue<string>(names);
            return () => queue.Count > 0 ? queue.Dequeue() : null;
        }

        [Test]
        public void SetCount_NamesSkipPlayerNamesCaseInsensitively()
        {
            var bots = new BotSettings();

            bots.SetCount(2, new[] { "ACE" }, Source("ace", "ACE", "BOB", "CAT"));

            Assert.That(bots.Bots[0].Name, Is.EqualTo("BOB"));
            Assert.That(bots.Bots[1].Name, Is.EqualTo("CAT"));
        }

        [Test]
        public void SetCount_NamesAreUniqueAmongBots()
        {
            var bots = new BotSettings();

            bots.SetCount(3, null, Source("BOB", "BOB", "BOB", "CAT", "DOG"));

            Assert.That(bots.Bots, Has.Count.EqualTo(3));
            Assert.That(new HashSet<string> { bots.Bots[0].Name, bots.Bots[1].Name, bots.Bots[2].Name }, Has.Count.EqualTo(3));
        }

        [Test]
        public void SetCount_WithoutSource_FallsBackToUnusedAiNames()
        {
            var bots = new BotSettings();

            bots.SetCount(2, new[] { "AI1" });

            Assert.That(bots.Bots[0].Name, Is.EqualTo("AI2"));
            Assert.That(bots.Bots[1].Name, Is.EqualTo("AI3"));
        }

        [Test]
        public void SetCount_Shrinking_KeepsEarlierBots()
        {
            var bots = new BotSettings();
            bots.SetCount(3, null, Source("BOB", "CAT", "DOG"));
            bots.SetDifficulty(0, BotDifficulty.Hard);

            bots.SetCount(1);

            Assert.That(bots.Count, Is.EqualTo(1));
            Assert.That(bots.Bots[0].Name, Is.EqualTo("BOB"));
            Assert.That(bots.Bots[0].Difficulty, Is.EqualTo(BotDifficulty.Hard));
        }

        [Test]
        public void SetCount_NewBotTakesLastBotsDifficulty()
        {
            var bots = new BotSettings();
            bots.SetCount(1, null, Source("BOB"));
            bots.SetDifficulty(0, BotDifficulty.Easy);

            bots.SetCount(2, null, Source("CAT"));

            Assert.That(bots.Bots[1].Difficulty, Is.EqualTo(BotDifficulty.Easy));
        }

        [Test]
        public void RenameConflicts_RenamesBotsAPlayerHasTaken()
        {
            var bots = new BotSettings();
            bots.SetCount(2, null, Source("BOB", "CAT"));

            bool changed = bots.RenameConflicts(new[] { "CAT" }, Source("DOG"));

            Assert.That(changed, Is.True);
            Assert.That(bots.Bots[0].Name, Is.EqualTo("BOB"));
            Assert.That(bots.Bots[1].Name, Is.EqualTo("DOG"));
        }

        [Test]
        public void Clone_IsIndependent()
        {
            var bots = new BotSettings();
            bots.SetCount(1, null, Source("BOB"));

            var copy = bots.Clone();
            bots.SetDifficulty(0, BotDifficulty.Hard);

            Assert.That(copy.Bots[0].Difficulty, Is.EqualTo(BotDifficulty.Normal));
        }
    }
}
