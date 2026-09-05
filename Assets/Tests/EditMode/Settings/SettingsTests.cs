using System.Threading.Tasks;
using CQC.Settings;
using NUnit.Framework;

namespace CQC.Settings.Tests
{
    public sealed class SettingsTests
    {
        [SettingsDefinition(2)]
        public sealed class TestSettings
        {
            public int Existing = 7;
            public string AddedInVersionTwo = "new default";
        }

        [Test]
        public void DeserializeAutomaticallyAddsFieldsMissingFromOlderFile()
        {
            const string oldXml = "<Settings><Version>1</Version><Values><Existing>12</Existing></Values></Settings>";

            TestSettings result = SettingsSerializer.Deserialize(oldXml, new TestSettings(), 2);

            Assert.That(result.Existing, Is.EqualTo(12));
            Assert.That(result.AddedInVersionTwo, Is.EqualTo("new default"));
        }

        [Test]
        public void GetReturnsDefaultBeforeAsyncLoadWithoutWaiting()
        {
            var service = new SettingsService<TestSettings>();

            Assert.That(service.Get(settings => settings.Existing, 99), Is.EqualTo(99));
            Assert.That(service.IsLoaded, Is.False);
        }

        [Test]
        public async Task SaveAndLoadCanUseCustomAsyncStorage()
        {
            var storage = new MemoryStorage();
            var source = new SettingsService<TestSettings>(storage: storage);
            source.Set(new TestSettings { Existing = 42, AddedInVersionTwo = "saved" });
            await source.SaveToDiskAsync();

            var loaded = new SettingsService<TestSettings>(storage: storage);
            await loaded.LoadAsync();

            Assert.That(loaded.Get(settings => settings.Existing), Is.EqualTo(42));
            Assert.That(loaded.Get(settings => settings.AddedInVersionTwo), Is.EqualTo("saved"));
        }

        private sealed class MemoryStorage : ISettingsStorage
        {
            private string contents;

            public Task<string> ReadAsync(string fileName) => Task.FromResult(contents);

            public Task WriteAsync(string fileName, string value)
            {
                contents = value;
                return Task.CompletedTask;
            }
        }
    }
}
