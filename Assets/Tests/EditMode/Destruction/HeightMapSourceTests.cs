using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.Destruction.Tests
{
    public class HeightMapSourceTests
    {
        private const string HeightLitShader = "PixelLight2D/PixelHeightLit2D";

        private readonly List<Object> m_Objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = m_Objects.Count - 1; i >= 0; i--)
            {
                if (m_Objects[i] != null)
                    Object.DestroyImmediate(m_Objects[i]);
            }

            m_Objects.Clear();
        }

        private T Track<T>(T value) where T : Object
        {
            m_Objects.Add(value);
            return value;
        }

        private Texture2D CreateTexture(int width, int height, string name, bool linear = false)
        {
            var texture = Track(new Texture2D(width, height, TextureFormat.RGBA32, false, linear) { name = name });
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte value = (byte)(i * 7 % 256);
                pixels[i] = new Color32(value, value, value, 255);
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private Sprite CreateSprite(Texture2D texture, params SecondarySpriteTexture[] secondaries)
        {
            return Track(Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                16f,
                0,
                SpriteMeshType.FullRect,
                Vector4.zero,
                false,
                secondaries));
        }

        private SpriteRenderer CreateRenderer(Sprite sprite, Material material = null)
        {
            var gameObject = Track(new GameObject("Height map source test"));
            SpriteRenderer renderer = gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (material != null)
                renderer.sharedMaterial = material;
            return renderer;
        }

        private Material CreateHeightLitMaterial(Texture2D heightMap)
        {
            Shader shader = Shader.Find(HeightLitShader);
            Assert.That(shader, Is.Not.Null, $"{HeightLitShader} shader is missing.");
            var material = Track(new Material(shader));
            material.SetTexture(HeightMapSource.HeightMapName, heightMap);
            return material;
        }

        private static SecondarySpriteTexture Secondary(string name, Texture2D texture)
        {
            return new SecondarySpriteTexture { name = name, texture = texture };
        }

        private static Texture2D FindSecondary(Sprite sprite, string name)
        {
            var secondaries = new SecondarySpriteTexture[sprite.GetSecondaryTextureCount()];
            sprite.GetSecondaryTextures(secondaries);
            foreach (SecondarySpriteTexture secondary in secondaries)
            {
                if (secondary.name == name)
                    return secondary.texture;
            }

            return null;
        }

        [Test]
        public void TryGetHeightTexture_PrefersTheSpriteSecondaryTextureOverTheMaterial()
        {
            Texture2D albedo = CreateTexture(8, 8, "Albedo");
            Texture2D spriteHeight = CreateTexture(8, 8, "Sprite Height", true);
            Texture2D materialHeight = CreateTexture(8, 8, "Material Height", true);
            Sprite sprite = CreateSprite(albedo, Secondary(HeightMapSource.HeightMapName, spriteHeight));
            SpriteRenderer renderer = CreateRenderer(sprite, CreateHeightLitMaterial(materialHeight));

            Assert.That(HeightMapSource.TryGetHeightTexture(renderer, out Texture2D found), Is.True);
            Assert.That(found, Is.SameAs(spriteHeight));
        }

        [Test]
        public void TryGetHeightTexture_FallsBackToTheMaterialHeightMap()
        {
            Texture2D albedo = CreateTexture(8, 8, "Albedo");
            Texture2D materialHeight = CreateTexture(8, 8, "Material Height", true);
            SpriteRenderer renderer = CreateRenderer(CreateSprite(albedo), CreateHeightLitMaterial(materialHeight));

            Assert.That(HeightMapSource.TryGetHeightTexture(renderer, out Texture2D found), Is.True);
            Assert.That(found, Is.SameAs(materialHeight));
        }

        [Test]
        public void TryGetHeightTexture_IgnoresOtherSecondaryTextures()
        {
            Texture2D albedo = CreateTexture(8, 8, "Albedo");
            Texture2D normal = CreateTexture(8, 8, "Normal", true);
            SpriteRenderer renderer = CreateRenderer(CreateSprite(albedo, Secondary("_NormalMap", normal)));

            Assert.That(HeightMapSource.TryGetHeightTexture(renderer, out Texture2D found), Is.False);
            Assert.That(found, Is.Null);
        }

        [Test]
        public void TryGetHeightTexture_ReturnsFalseForMissingRendererOrSprite()
        {
            Assert.That(HeightMapSource.TryGetHeightTexture(null, out _), Is.False);
            Assert.That(HeightMapSource.TryGetHeightTexture(CreateRenderer(null), out _), Is.False);
        }

        [Test]
        public void TryGetHeightTexture_RejectsAHeightMapOfADifferentSize()
        {
            Texture2D albedo = CreateTexture(8, 8, "Albedo");
            Texture2D height = CreateTexture(4, 4, "Small Height", true);
            SpriteRenderer renderer = CreateRenderer(CreateSprite(albedo, Secondary(HeightMapSource.HeightMapName, height)));

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Small Height.*4x4.*8x8"));
            Assert.That(HeightMapSource.TryGetHeightTexture(renderer, out Texture2D found), Is.False);
            Assert.That(found, Is.Null);
        }

        [Test]
        public void CreateSprite_KeepsOtherSecondaryTexturesAndReplacesTheHeightMap()
        {
            Texture2D albedo = CreateTexture(8, 8, "Albedo");
            Texture2D normal = CreateTexture(8, 8, "Normal", true);
            Texture2D oldHeight = CreateTexture(8, 8, "Old Height", true);
            Texture2D newHeight = CreateTexture(8, 8, "New Height", true);
            Sprite source = CreateSprite(
                albedo,
                Secondary("_NormalMap", normal),
                Secondary(HeightMapSource.HeightMapName, oldHeight));

            Sprite sprite = Track(HeightMapSource.CreateSprite(
                albedo, source.rect, new Vector2(0.5f, 0.5f), 16f, Vector4.zero, source, true, newHeight));

            Assert.That(sprite.GetSecondaryTextureCount(), Is.EqualTo(2));
            Assert.That(FindSecondary(sprite, "_NormalMap"), Is.SameAs(normal));
            Assert.That(FindSecondary(sprite, HeightMapSource.HeightMapName), Is.SameAs(newHeight));
        }

        [Test]
        public void CreateSprite_WithANewLayoutKeepsOnlyTheNewHeightMap()
        {
            Texture2D albedo = CreateTexture(8, 8, "Albedo");
            Texture2D normal = CreateTexture(8, 8, "Normal", true);
            Texture2D fragmentAlbedo = CreateTexture(4, 4, "Fragment");
            Texture2D fragmentHeight = CreateTexture(4, 4, "Fragment Height", true);
            Sprite source = CreateSprite(albedo, Secondary("_NormalMap", normal));

            Sprite sprite = Track(HeightMapSource.CreateSprite(
                fragmentAlbedo, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f), 16f, Vector4.zero, source, false, fragmentHeight));

            Assert.That(sprite.GetSecondaryTextureCount(), Is.EqualTo(1));
            Assert.That(FindSecondary(sprite, HeightMapSource.HeightMapName), Is.SameAs(fragmentHeight));
        }

        [Test]
        public void CreateSprite_WithoutAHeightMapMatchesAPlainSprite()
        {
            Texture2D albedo = CreateTexture(8, 8, "Albedo");
            Sprite source = CreateSprite(albedo);

            Sprite sprite = Track(HeightMapSource.CreateSprite(
                albedo, new Rect(2f, 2f, 4f, 4f), new Vector2(0.25f, 0.75f), 32f, new Vector4(1f, 1f, 1f, 1f), source, true, null));

            Assert.That(sprite.GetSecondaryTextureCount(), Is.Zero);
            Assert.That(sprite.rect, Is.EqualTo(new Rect(2f, 2f, 4f, 4f)));
            Assert.That(sprite.pivot, Is.EqualTo(new Vector2(1f, 3f)));
            Assert.That(sprite.pixelsPerUnit, Is.EqualTo(32f));
            Assert.That(sprite.border, Is.EqualTo(new Vector4(1f, 1f, 1f, 1f)));
        }

        [Test]
        public void CreateHeightTexture_IsLinearPointFilteredAndClamped()
        {
            Texture2D texture = Track(HeightMapSource.CreateHeightTexture(6, 3, "Runtime Height"));

            Assert.That(texture.width, Is.EqualTo(6));
            Assert.That(texture.height, Is.EqualTo(3));
            Assert.That(texture.isDataSRGB, Is.False);
            Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(texture.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(texture.name, Is.EqualTo("Runtime Height"));
        }

        [Test]
        public void CopyHeights_ReadsANonReadableHeightMapByteExact()
        {
            // A full 0-255 ramp catches any sRGB conversion on the GPU fallback path.
            const int size = 16;
            var expected = new Color32[size * size];
            for (int i = 0; i < expected.Length; i++)
            {
                byte value = (byte)i;
                expected[i] = new Color32(value, value, value, 255);
            }

            Texture2D texture = Track(HeightMapSource.CreateHeightTexture(size, size, "Non-readable Height"));
            texture.SetPixels32(expected);
            texture.Apply(false, true);
            Assert.That(texture.isReadable, Is.False);

            using var heights = new NativeArray<Color32>(expected.Length, Allocator.Temp);
            Assert.That(HeightMapSource.CopyHeights(texture, heights), Is.True);
            for (int i = 0; i < expected.Length; i++)
                Assert.That(heights[i].r, Is.EqualTo(expected[i].r), $"Height {i}");
        }

        [Test]
        public void CopyHeights_ReadsAReadableHeightMapByteExact()
        {
            Texture2D texture = CreateTexture(8, 8, "Readable Height", true);
            Color32[] expected = texture.GetPixels32();

            using var heights = new NativeArray<Color32>(expected.Length, Allocator.Temp);
            Assert.That(HeightMapSource.CopyHeights(texture, heights), Is.True);
            Assert.That(heights.ToArray(), Is.EqualTo(expected));
        }

        [Test]
        public void CopyHeights_RejectsADestinationThatIsTooSmall()
        {
            Texture2D texture = CreateTexture(8, 8, "Height", true);
            using var heights = new NativeArray<Color32>(10, Allocator.Temp);

            Assert.That(HeightMapSource.CopyHeights(texture, heights), Is.False);
        }
    }
}
