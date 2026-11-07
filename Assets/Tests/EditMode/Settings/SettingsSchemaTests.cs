using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace CQC.Settings.Tests
{
    public sealed class SettingsSchemaTests
    {
        private sealed class Fixture
        {
            [SettingCategory("Cat.B", 1)] [SettingToggle("B.Second", 1)] public bool BSecond;
            [SettingCategory("Cat.A", 0)] [SettingSlider("A.Only", 0f, 10f, 1f)] public float AOnly = 5f;
            [SettingCategory("Cat.B", 1)] [SettingToggle("B.First", 0)] public bool BFirst;
            public int Hidden;
        }

        private sealed class PlatformFixture
        {
            [SettingCategory("Cat.A", 0)] [SettingToggle("A.Everywhere")] public bool Everywhere;
            [SettingCategory("Cat.A", 0)] [SettingPlatforms(SettingPlatform.Windows)] [SettingToggle("A.WindowsOnly", 1)] public bool WindowsOnly;
            [SettingCategory("Cat.Deck", 1)] [SettingPlatforms(SettingPlatform.SteamDeck | SettingPlatform.Linux)] [SettingToggle("Deck.Only")] public bool DeckOnly;
        }

        private sealed class MemoryStorage : ISettingsStorage
        {
            public readonly Dictionary<string, string> Files = new();
            public Task<string> ReadAsync(string fileName) => Task.FromResult(Files.TryGetValue(fileName, out var x) ? x : null);
            public Task WriteAsync(string fileName, string contents) { Files[fileName] = contents; return Task.CompletedTask; }
        }

        [Test]
        public void Schema_GroupsAndSortsCategoriesAndRows()
        {
            var categories = SettingsSchema.For<Fixture>();
            Assert.That(categories.Select(c => c.LabelKey), Is.EqualTo(new[] { "Cat.A", "Cat.B" }));
            Assert.That(categories[1].Entries.Select(e => e.Name), Is.EqualTo(new[] { "BFirst", "BSecond" }));
            Assert.That(categories.SelectMany(c => c.Entries).Any(e => e.Name == "Hidden"), Is.False);
            Assert.That(categories[0].Entries[0].Kind, Is.EqualTo(SettingKind.Slider));
        }

        [Test]
        public void Schema_LeavesOutRowsAndEmptyCategoriesForOtherPlatforms()
        {
            var windows = SettingsSchema.For(typeof(PlatformFixture), SettingPlatform.Windows);
            Assert.That(windows.Select(c => c.LabelKey), Is.EqualTo(new[] { "Cat.A" }));
            Assert.That(windows[0].Entries.Select(e => e.Name), Is.EqualTo(new[] { "Everywhere", "WindowsOnly" }));

            var deck = SettingsSchema.For(typeof(PlatformFixture), SettingPlatform.SteamDeck);
            Assert.That(deck.Select(c => c.LabelKey), Is.EqualTo(new[] { "Cat.A", "Cat.Deck" }));
            Assert.That(deck[0].Entries.Select(e => e.Name), Is.EqualTo(new[] { "Everywhere" }));
        }

        [Test]
        public void Schema_ForUsesThePlatformOverride()
        {
            try {
                SettingPlatforms.Override(SettingPlatform.Switch);
                Assert.That(SettingsSchema.For<PlatformFixture>().SelectMany(c => c.Entries).Select(e => e.Name), Is.EqualTo(new[] { "Everywhere" }));
            } finally {
                SettingPlatforms.Override(null);
            }
        }

        [Test]
        public void GameSettings_EveryMenuFieldHasACategoryAndLabel()
        {
            foreach (var entry in SettingsSchema.For<GameSettings>().SelectMany(c => c.Entries))
                Assert.That(entry.LabelKey, Is.Not.Empty, entry.Name);
        }

        [Test]
        public async Task Service_SavesAndReloadsThroughXml()
        {
            var storage = new MemoryStorage();
            var first = new SettingsService<GameSettings>(storage: storage);
            await first.LoadAsync();
            first.GetSettings().MusicVolume = 0.25f;
            await first.SaveToDiskAsync();
            StringAssert.Contains("<MusicVolume>0.25</MusicVolume>", storage.Files["GameSettings.xml"]);

            var second = new SettingsService<GameSettings>(storage: storage);
            await second.LoadAsync();
            Assert.That(second.GetSettings().MusicVolume, Is.EqualTo(0.25f));
        }

        [Test]
        public void Deserialize_OldFileWithRemovedFieldStillLoads()
        {
            const string old = "<?xml version=\"1.0\" encoding=\"utf-8\"?><Settings><Version>1</Version><Values><alwaysUseCenterMiniMap>true</alwaysUseCenterMiniMap><SfxVolume>0.5</SfxVolume></Values></Settings>";
            var values = SettingsSerializer.Deserialize(old, new GameSettings(), 2);
            Assert.That(values.SfxVolume, Is.EqualTo(0.5f));
            Assert.That(values.MasterVolume, Is.EqualTo(1f));
        }
    }
}
