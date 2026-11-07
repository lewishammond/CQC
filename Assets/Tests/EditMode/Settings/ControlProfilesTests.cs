using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Settings.Tests
{
    public sealed class ControlProfilesTests
    {
        private sealed class MemoryStorage : ISettingsStorage
        {
            public readonly Dictionary<string, string> Files = new();
            public Task<string> ReadAsync(string fileName) => Task.FromResult(Files.TryGetValue(fileName, out var x) ? x : null);
            public Task WriteAsync(string fileName, string contents) { Files[fileName] = contents; return Task.CompletedTask; }
        }

        private MemoryStorage m_Storage;

        [SetUp]
        public void SetUp()
        {
            m_Storage = new MemoryStorage();
            ControlProfiles.UseStorage(m_Storage);
            ControlProfiles.LoadAsync().GetAwaiter().GetResult(); // memory storage completes synchronously
        }

        [TearDown]
        public void TearDown() => ControlProfiles.UseStorage(null);

        [Test]
        public void PadWithoutOverride_UsesDefaultControls()
        {
            ControlProfiles.Default.MoveDeadZone = 0.3f;
            Assert.That(ControlProfiles.HasOverride("pad"), Is.False);
            Assert.That(ControlProfiles.Resolve("pad").MoveDeadZone, Is.EqualTo(0.3f));
        }

        [Test]
        public void Override_StartsAsCopyOfDefaultAndThenDiverges()
        {
            ControlProfiles.Default.Rumble = 0.4f;
            var own = ControlProfiles.GetOrCreateOverride("pad");
            Assert.That(own.Rumble, Is.EqualTo(0.4f));
            own.Rumble = 0f;
            Assert.That(ControlProfiles.Resolve("pad").Rumble, Is.EqualTo(0f));
            Assert.That(ControlProfiles.Default.Rumble, Is.EqualTo(0.4f));
            Assert.That(ControlProfiles.Resolve("other").Rumble, Is.EqualTo(0.4f));
        }

        [Test]
        public void RemoveOverride_FallsBackToDefault()
        {
            ControlProfiles.GetOrCreateOverride("pad").ToggleFire = true;
            ControlProfiles.RemoveOverride("pad");
            Assert.That(ControlProfiles.HasOverride("pad"), Is.False);
            Assert.That(ControlProfiles.Resolve("pad").ToggleFire, Is.False);
        }

        [Test]
        public async Task SaveAndReload_KeepsDefaultAndPadOverrides()
        {
            ControlProfiles.Default.AimDeadZone = 0.25f;
            ControlProfiles.GetOrCreateOverride("XInputControllerWindows#0").GamepadBindings = "{\"bindings\":[]}";
            await ControlProfiles.SaveAsync();
            Assert.That(ControlProfiles.IsDirty, Is.False);

            ControlProfiles.UseStorage(m_Storage);
            await ControlProfiles.LoadAsync();
            Assert.That(ControlProfiles.Default.AimDeadZone, Is.EqualTo(0.25f));
            Assert.That(ControlProfiles.Resolve("XInputControllerWindows#0").GamepadBindings, Is.EqualTo("{\"bindings\":[]}"));
        }

        [Test]
        public void Revert_DropsUnsavedEdits()
        {
            ControlProfiles.GetOrCreateOverride("pad").Rumble = 0.1f;
            Assert.That(ControlProfiles.IsDirty, Is.True);
            ControlProfiles.Revert();
            Assert.That(ControlProfiles.HasOverride("pad"), Is.False);
            Assert.That(ControlProfiles.IsDirty, Is.False);
        }

        [Test]
        public void DeadZone_RemovesInsideAndRescalesOutside()
        {
            Assert.That(ControlPads.ApplyDeadZone(new Vector2(0.1f, 0f), 0.2f), Is.EqualTo(Vector2.zero));
            Assert.That(ControlPads.ApplyDeadZone(new Vector2(1f, 0f), 0.2f).x, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(ControlPads.ApplyDeadZone(new Vector2(0.6f, 0f), 0.2f).x, Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void ControlsSchema_HasProfileRowsOnControlsTab()
        {
            var entries = SettingsSchema.For<PlayerControlSettings>().SelectMany(c => c.Entries).ToList();
            Assert.That(entries.Select(e => e.Kind), Has.Member(SettingKind.Action));
            Assert.That(SettingsSchema.For<PlayerControlSettings>().Select(c => c.LabelKey), Is.EqualTo(new[] { "Settings.Category.Controls" }));
        }

        [Test]
        public void DynamicChoice_FillsFromRegisteredProvider()
        {
            SettingOptionProviders.Register("test.options", list => {
                list.Add(new SettingOption("a", "A"));
                list.Add(new SettingOption("b", "B"));
            });
            try {
                var options = new List<SettingOption>();
                SettingOptionProviders.Fill("test.options", options);
                Assert.That(options.Select(o => o.Value), Is.EqualTo(new[] { "a", "b" }));
                SettingOptionProviders.Fill("missing", options);
                Assert.That(options, Is.Empty);
            } finally {
                SettingOptionProviders.Unregister("test.options");
            }
        }

        [Test]
        public void GameSettings_DisplayRowsAskToKeep()
        {
            var entries = SettingsSchema.For(typeof(GameSettings), SettingPlatform.Windows).SelectMany(c => c.Entries).ToList();
            Assert.That(entries.Single(e => e.Name == nameof(GameSettings.Resolution)).RequiresConfirm, Is.True);
            Assert.That(entries.Single(e => e.Name == nameof(GameSettings.VSync)).RequiresConfirm, Is.False);
            var deck = SettingsSchema.For(typeof(GameSettings), SettingPlatform.SteamDeck).SelectMany(c => c.Entries);
            Assert.That(deck.Any(e => e.Name == nameof(GameSettings.Resolution)), Is.False);
        }
    }
}
