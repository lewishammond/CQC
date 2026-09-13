using NUnit.Framework;

namespace CQC.Game.UI.InputGlyphs.Tests
{
    public sealed class ControlGlyphsTests
    {
        [TearDown]
        public void TearDown()
        {
            ControlGlyphs.ShowAll();
        }

        [Test]
        public void ShowOnlyControlsFor_PlayStation_UsesOnlyPlayStation()
        {
            ControlGlyphs.ShowOnlyControlsFor(InputGlyphSet.PlayStation);

            Assert.That(ControlGlyphs.IsOverridden, Is.True);
            Assert.That(ControlGlyphs.ShownControls, Is.EqualTo(InputGlyphSet.PlayStation));
            Assert.That(ControlGlyphs.TryGetOverride(out InputGlyphSet controls), Is.True);
            Assert.That(controls, Is.EqualTo(InputGlyphSet.PlayStation));
        }

        [Test]
        public void ShowOnlyControlsFor_MultipleFamilies_PreservesAllRequestedFamilies()
        {
            InputGlyphSet expected = InputGlyphSet.KeyboardMouse | InputGlyphSet.Xbox;
            ControlGlyphs.ShowOnlyControlsFor(expected);

            Assert.That(ControlGlyphs.ShownControls, Is.EqualTo(expected));
        }

        [Test]
        public void ShowAll_ClearsThePlatformOverride()
        {
            ControlGlyphs.ShowOnlyControlsFor(InputGlyphSet.Switch2);
            ControlGlyphs.ShowAll();

            Assert.That(ControlGlyphs.IsOverridden, Is.False);
            Assert.That(ControlGlyphs.TryGetOverride(out _), Is.False);
        }

        [Test]
        public void ControllerGlyph_SourceAssetExists()
        {
            const string glyphPath = "Assets/Sprites/UI/ControllerGlyps/Xbox Series/Vector/xbox_button_a.svg";
            Assert.That(System.IO.File.Exists(glyphPath), Is.True, "Representative controller glyph is missing.");
        }
    }
}
