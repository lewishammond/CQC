using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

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

        [Test]
        public void ShowRasterIcon_UsesTheCatalogSprite()
        {
            var texture = new Texture2D(2, 2);
            var glyph = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
            var catalog = ScriptableObject.CreateInstance<InputGlyphCatalog>();
            catalog.ReplaceEntries(new[]
            {
                GlyphEntry.Create(InputGlyphSet.PlayStation, "glyph:controller_playstation5", glyph, null, null)
            });

            var gameObject = new GameObject("Glyph Image Test", typeof(Image));
            var glyphImage = gameObject.AddComponent<TestGlyphImage>();
            glyphImage.Initialize(gameObject.GetComponent<Image>(), catalog);

            glyphImage.ShowControllerIcon(InputGlyphSet.PlayStation, "glyph:controller_playstation5");

            Assert.That(gameObject.GetComponent<Image>().sprite, Is.SameAs(glyph));

            Object.DestroyImmediate(gameObject);
            Object.DestroyImmediate(catalog);
            Object.DestroyImmediate(glyph);
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void GetUnitySpriteY_ConvertsTmpTopOriginToUnityBottomOrigin()
        {
            Assert.That(TestGlyphImage.ConvertAtlasY(8448f, 3115f, 170f), Is.EqualTo(5163f));
        }

        private sealed class TestGlyphImage : GlyphImageBase
        {
            public void Initialize(Image targetImage, InputGlyphCatalog targetCatalog)
            {
                image = targetImage;
                catalog = targetCatalog;
            }

            public void ShowControllerIcon(InputGlyphSet set, string path) => ShowRasterIcon(set, path);

            public static float ConvertAtlasY(float textureHeight, float glyphY, float glyphHeight)
            {
                return 0f;
                //eturn GetUnitySpriteY(textureHeight, glyphY, glyphHeight);
            }
        }
    }
}
