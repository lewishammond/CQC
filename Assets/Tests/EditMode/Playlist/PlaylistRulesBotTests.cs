using NUnit.Framework;

namespace CQC.Game.Playlists.Tests
{
    public sealed class PlaylistRulesBotTests
    {
        private static readonly PlayerRange TwoToFour = new(2, 4);

        [Test]
        public void HumanRange_AllowsOneUpToMax()
        {
            Assert.That(PlaylistRules.HumanRange(TwoToFour), Is.EqualTo(new PlayerRange(1, 4)));
            Assert.That(PlaylistRules.HumanRange(PlayerRange.Empty).IsEmpty, Is.True);
        }

        [Test]
        public void BotRange_ShortOfPlayers_RequiresBotsToReachMin()
        {
            Assert.That(PlaylistRules.BotRange(TwoToFour, 1), Is.EqualTo(new PlayerRange(1, 3)));
        }

        [Test]
        public void BotRange_EnoughPlayers_StartsAtZero()
        {
            Assert.That(PlaylistRules.BotRange(TwoToFour, 2), Is.EqualTo(new PlayerRange(0, 2)));
        }

        [Test]
        public void BotRange_FullRoster_AllowsNoBots()
        {
            Assert.That(PlaylistRules.BotRange(TwoToFour, 4), Is.EqualTo(new PlayerRange(0, 0)));
        }

        [Test]
        public void BotRange_TooManyOrNoHumans_IsEmpty()
        {
            Assert.That(PlaylistRules.BotRange(TwoToFour, 5).IsEmpty, Is.True);
            Assert.That(PlaylistRules.BotRange(TwoToFour, 0).IsEmpty, Is.True);
        }

        [TestCase(1, 0, 1)]
        [TestCase(1, 9, 3)]
        [TestCase(3, 5, 1)]
        [TestCase(2, 0, 0)]
        [TestCase(5, 2, 0)]
        public void ClampBots_KeepsTotalWithinRange(int humans, int requested, int expected)
        {
            Assert.That(PlaylistRules.ClampBots(TwoToFour, humans, requested), Is.EqualTo(expected));
        }
    }
}
