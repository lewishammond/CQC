using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using CQC.Game.Playlists.Save;
using NUnit.Framework;

namespace CQC.Game.Playlists.Tests
{
    public sealed class PlaylistSerializerTests
    {
        private static readonly DateTime SavedAt = new(2026, 10, 4, 12, 0, 0, DateTimeKind.Utc);
        private PlaylistTestContent m_Content;

        [SetUp]
        public void SetUp() => m_Content = new PlaylistTestContent();

        [TearDown]
        public void TearDown() => m_Content.Dispose();

        [Test]
        public void Json_RoundTripsEntriesNameAndRandomMaps()
        {
            var map = m_Content.Map(1, 4, variantCount: 2);
            var a = m_Content.Mode("A", 1, 4, map);
            var b = m_Content.Mode("B", 2, 4, map);
            var playlist = new Playlist { Name = "Friday Night" };
            playlist.Add(a, map, map.Variants[1]);
            playlist.Add(b, null, null);

            string json = PlaylistSerializer.ToJson(playlist, SavedAt);
            var warnings = new List<string>();
            bool ok = PlaylistSerializer.TryFromJson(json, new FakeResolver(a, b), out var loaded, warnings);

            Assert.That(ok, Is.True);
            Assert.That(warnings, Is.Empty);
            Assert.That(loaded.Name, Is.EqualTo("Friday Night"));
            Assert.That(loaded.Count, Is.EqualTo(2));
            Assert.That(loaded[0].Mode, Is.SameAs(a));
            Assert.That(loaded[0].Map, Is.SameAs(map));
            Assert.That(loaded[0].Variant, Is.SameAs(map.Variants[1]));
            Assert.That(loaded[1].Mode, Is.SameAs(b));
            Assert.That(loaded[1].IsRandomMap, Is.True);
        }

        [Test]
        public void TryReadInfo_ReadsNameCountAndSaveTime()
        {
            var map = m_Content.Map(1, 4);
            var a = m_Content.Mode("A", 1, 4, map);
            var playlist = new Playlist { Name = "Friday Night" };
            playlist.Add(a, map, map.Variants[0]);
            playlist.Add(a, null, null);

            bool ok = PlaylistSerializer.TryReadInfo(PlaylistSerializer.ToBytes(playlist, SavedAt), "playlist-friday-night",
                PlaylistSource.Local, out var info);

            Assert.That(ok, Is.True);
            Assert.That(info.Id, Is.EqualTo("playlist-friday-night"));
            Assert.That(info.DisplayName, Is.EqualTo("Friday Night"));
            Assert.That(info.EntryCount, Is.EqualTo(2));
            Assert.That(info.SavedAtUtc, Is.EqualTo(SavedAt));
            Assert.That(info.Source, Is.EqualTo(PlaylistSource.Local));
            Assert.That(info.IsReady, Is.True);
        }

        [Test]
        public void TryReadInfo_ReturnsFalse_ForUnreadableData()
        {
            Assert.That(PlaylistSerializer.TryReadInfo(null, "x", PlaylistSource.Local, out _), Is.False);
            Assert.That(PlaylistSerializer.TryReadInfo(System.Text.Encoding.UTF8.GetBytes("not json"), "x", PlaylistSource.Local, out _), Is.False);
        }

        [Test]
        public void SaveData_StoresContentIdsAndVersion()
        {
            var map = m_Content.Map(1, 4);
            var mode = m_Content.Mode("A", 1, 4, map);
            var playlist = new Playlist();
            playlist.Add(mode, map, map.Variants[0]);

            var data = PlaylistSerializer.ToSaveData(playlist, SavedAt);

            Assert.That(data.version, Is.EqualTo(PlaylistSaveData.CurrentVersion));
            Assert.That(data.entries[0].mode, Is.EqualTo(mode.ContentId));
            Assert.That(data.entries[0].map, Is.EqualTo(map.ContentId));
            Assert.That(data.entries[0].variant, Is.EqualTo(map.Variants[0].ContentId));
            Assert.That(data.savedAt, Does.StartWith("2026-10-04T12:00:00"));
        }

        [Test]
        public void TryFromJson_SkipsEntriesWhoseContentIsMissing()
        {
            var map = m_Content.Map(1, 4);
            var kept = m_Content.Mode("Kept", 1, 4, map);
            var removed = m_Content.Mode("Removed", 1, 4, map);
            var playlist = new Playlist();
            playlist.Add(removed, null, null);
            playlist.Add(kept, map, map.Variants[0]);
            string json = PlaylistSerializer.ToJson(playlist, SavedAt);

            var warnings = new List<string>();
            PlaylistSerializer.TryFromJson(json, new FakeResolver(kept), out var loaded, warnings);

            Assert.That(loaded.Count, Is.EqualTo(1));
            Assert.That(loaded[0].Mode, Is.SameAs(kept));
            Assert.That(warnings, Has.Count.EqualTo(1).And.Some.Contains("game mode not found"));
        }

        [TestCase("")]
        [TestCase("{not json")]
        public void TryFromJson_ReturnsFalse_ForUnreadableData(string json)
        {
            Assert.That(PlaylistSerializer.TryFromJson(json, new FakeResolver(), out var loaded, new List<string>()), Is.False);
            Assert.That(loaded, Is.Null);
        }

        [TestCase("Friday Night!", "playlist-friday-night")]
        [TestCase("  --Ünïcode  ", "playlist-n-code")]
        [TestCase("", "playlist-untitled")]
        public void ToSaveName_IsLowercaseSlug(string displayName, string expected)
        {
            Assert.That(PlaylistSerializer.ToSaveName(displayName), Is.EqualTo(expected));
        }

        [Test]
        public void ToSaveName_AvoidsExistingNamesAndStaysShort()
        {
            var existing = new HashSet<string> { "playlist-mix", "playlist-mix-2" };

            Assert.That(PlaylistSerializer.ToSaveName("Mix", existing), Is.EqualTo("playlist-mix-3"));
            Assert.That(PlaylistSerializer.ToSaveName(new string('a', 100)).Length, Is.LessThanOrEqualTo(PlaylistSerializer.MaxSaveNameLength));
        }

        private sealed class FakeResolver : IPlaylistContentResolver
        {
            private readonly GameModeDescription[] m_Modes;

            public FakeResolver(params GameModeDescription[] modes) => m_Modes = modes;

            public bool TryGetMode(string contentId, out GameModeDescription mode)
            {
                mode = Array.Find(m_Modes, m => m.ContentId == contentId);
                return mode != null;
            }

            public bool TryGetMap(GameModeDescription mode, string contentId, out Map map)
            {
                var choices = new List<MapChoice>();
                mode.GetMapChoices(choices);
                map = choices.Find(c => c.Map.ContentId == contentId)?.Map;
                return map != null;
            }

            public bool TryGetMapVariant(GameModeDescription mode, Map map, string contentId, out MapVariant variant)
            {
                variant = null;
                foreach (var candidate in map.Variants) {
                    if (candidate.ContentId == contentId)
                        variant = candidate;
                }
                return variant != null;
            }
        }
    }
}
