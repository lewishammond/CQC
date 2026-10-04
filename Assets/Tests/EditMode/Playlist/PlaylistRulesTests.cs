using System;
using CQC.Game.Release;
using NUnit.Framework;

namespace CQC.Game.Playlists.Tests
{
    public sealed class PlaylistRulesTests
    {
        private PlaylistTestContent m_Content;

        [SetUp]
        public void SetUp() => m_Content = new PlaylistTestContent();

        [TearDown]
        public void TearDown() => m_Content.Dispose();

        [Test]
        public void PickRandomMap_OnlyPicksMapsAllowingThePlayerCount()
        {
            var solo = m_Content.Map(1, 1);
            var teams = m_Content.Map(2, 4, variantCount: 2);
            var mode = m_Content.Mode("Any", 1, 4, solo, teams);
            var random = new Random(1234);

            for (int i = 0; i < 50; i++)
                Assert.That(PlaylistRules.PickRandomMap(mode, 3, random).Map, Is.SameAs(teams));
        }

        [Test]
        public void PickRandomMap_NeverPicksLockedMaps()
        {
            var unlocked = m_Content.Map(1, 4);
            var locked = m_Content.Map(1, 4, release: ReleaseFlags.None);
            var mode = m_Content.Mode("Any", 1, 4, unlocked, locked);
            var random = new Random(99);

            for (int i = 0; i < 50; i++)
                Assert.That(PlaylistRules.PickRandomMap(mode, 2, random).Map, Is.SameAs(unlocked));
        }

        [Test]
        public void PickRandomMap_FallsBackToAnyUnlockedMap_WhenNoneAllowThePlayerCount()
        {
            var teams = m_Content.Map(2, 4);
            var mode = m_Content.Mode("Any", 1, 4, teams);

            Assert.That(PlaylistRules.PickRandomMap(mode, 1, new Random(1)).Map, Is.SameAs(teams));
        }

        [Test]
        public void PickRandomMap_ReturnsNull_WhenModeHasNoUnlockedMap()
        {
            var mode = m_Content.Mode("Empty", 1, 4, m_Content.Map(1, 4, release: ReleaseFlags.None));

            Assert.That(PlaylistRules.PickRandomMap(mode, 2, new Random(1)), Is.Null);
        }

        [Test]
        public void HasMapFitting_ChecksModeAndMapAgainstAllowedRange()
        {
            var solo = m_Content.Map(1, 1);
            var mode = m_Content.Mode("Any", 1, 4, solo);

            Assert.That(PlaylistRules.HasMapFitting(mode, new PlayerRange(1, 2)), Is.True);
            Assert.That(PlaylistRules.HasMapFitting(mode, new PlayerRange(2, 4)), Is.False);
            Assert.That(PlaylistRules.HasMapFitting(m_Content.Mode("Teams", 3, 4, m_Content.Map(1, 4)), new PlayerRange(1, 2)), Is.False);
        }
    }
}
