using System;
using CQC.Game.Release;
using NUnit.Framework;

namespace CQC.Game.Playlists.Tests
{
    public sealed class PlaylistTests
    {
        private PlaylistTestContent m_Content;

        [SetUp]
        public void SetUp() => m_Content = new PlaylistTestContent();

        [TearDown]
        public void TearDown() => m_Content.Dispose();

        [Test]
        public void PlayerRange_IsIntersectionOfEveryEntry()
        {
            var map = m_Content.Map(1, 4);
            var playlist = new Playlist();
            playlist.Add(m_Content.Mode("A", 1, 3, map), map, map.Variants[0]);
            playlist.Add(m_Content.Mode("B", 2, 4, map), map, map.Variants[0]);

            Assert.That(playlist.PlayerRange, Is.EqualTo(new PlayerRange(2, 3)));
        }

        [Test]
        public void PlayerRange_IncludesTheMapsLimits()
        {
            var map = m_Content.Map(2, 2);
            var playlist = new Playlist();
            playlist.Add(m_Content.Mode("A", 1, 4, map), map, map.Variants[0]);

            Assert.That(playlist.PlayerRange, Is.EqualTo(new PlayerRange(2, 2)));
        }

        [Test]
        public void Add_Throws_WhenEntrySharesNoPlayerCount()
        {
            var map = m_Content.Map(1, 4);
            var solo = m_Content.Mode("Solo", 1, 1, map);
            var teams = m_Content.Mode("Teams", 2, 4, map);
            var playlist = new Playlist();
            playlist.Add(solo, map, map.Variants[0]);

            Assert.That(playlist.CanAdd(teams, map), Is.False);
            Assert.Throws<InvalidOperationException>(() => playlist.Add(teams, map, map.Variants[0]));
            Assert.That(playlist.Count, Is.EqualTo(1));
        }

        [Test]
        public void RandomEntry_CoversEveryUnlockedMap()
        {
            var small = m_Content.Map(1, 2);
            var large = m_Content.Map(3, 4);
            var locked = m_Content.Map(1, 1, release: ReleaseFlags.None);
            var mode = m_Content.Mode("Any", 1, 4, small, large, locked);

            Assert.That(new PlaylistEntry(mode).PlayerRange, Is.EqualTo(new PlayerRange(1, 4)));
            Assert.That(new PlaylistEntry(mode).IsRandomMap, Is.True);
        }

        [Test]
        public void RemoveLast_And_RemoveAt_RaiseChanged()
        {
            var map = m_Content.Map(1, 4);
            var mode = m_Content.Mode("A", 1, 4, map);
            var playlist = new Playlist();
            playlist.Add(mode, null, null);
            playlist.Add(mode, map, map.Variants[0]);
            playlist.Add(mode, null, null);
            int changes = 0;
            playlist.Changed += () => changes++;

            Assert.That(playlist.RemoveLast(), Is.True);
            playlist.RemoveAt(0);

            Assert.That(changes, Is.EqualTo(2));
            Assert.That(playlist.Count, Is.EqualTo(1));
            Assert.That(playlist[0].Variant, Is.SameAs(map.Variants[0]));
        }

        [Test]
        public void Entry_KeepsTheChosenMap_WhenMapsShareAVariant()
        {
            var original = m_Content.Map(2, 4);
            var reuse = m_Content.Map(1, 4);
            var shared = original.Variants[0];
            var mode = m_Content.Mode("A", 1, 4, original, reuse);
            var playlist = new Playlist();

            var entry = playlist.Add(mode, reuse, shared);

            Assert.That(entry.Map, Is.SameAs(reuse));
            Assert.That(shared.Map, Is.SameAs(original));
            Assert.That(entry.PlayerRange, Is.EqualTo(new PlayerRange(1, 4)));
        }

        [Test]
        public void Entry_Throws_WhenOnlyMapOrVariantIsGiven()
        {
            var map = m_Content.Map(1, 4);
            var mode = m_Content.Mode("A", 1, 4, map);

            Assert.Throws<ArgumentException>(() => new PlaylistEntry(mode, map, null));
            Assert.Throws<ArgumentException>(() => new PlaylistEntry(mode, null, map.Variants[0]));
        }

        [Test]
        public void RemoveLast_ReturnsFalse_WhenEmpty()
        {
            Assert.That(new Playlist().RemoveLast(), Is.False);
        }

        [Test]
        public void Clear_RemovesEntriesAndName()
        {
            var map = m_Content.Map(1, 4);
            var playlist = new Playlist { Name = "Friday" };
            playlist.Add(m_Content.Mode("A", 1, 4, map), null, null);

            playlist.Clear();

            Assert.That(playlist.IsEmpty, Is.True);
            Assert.That(playlist.Name, Is.Null);
            Assert.That(playlist.PlayerRange, Is.EqualTo(PlayerRange.Any));
        }
    }
}
