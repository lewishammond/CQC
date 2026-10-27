using System.Globalization;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Destruction.Editor
{
    /// <summary>
    /// Bakes a destruction map for a <see cref="DestructionObject"/> from the signed distance field of its sprite:
    /// fully destructible at the edge, fading to indestructible towards the core. Written as a PNG next to the
    /// sprite's source art and assigned to the object's destruction map, so no map has to be painted by hand.
    /// </summary>
    public static class EdgeDepthMapBaker
    {
        // Matches DestructionObjectSettings' default alpha threshold: any visible texel is solid.
        private const byte k_AlphaThreshold = 1;
        private const float k_MinimumFalloff = 0.0001f;

        /// <summary>
        /// Destructibility (0 = indestructible, 255 = fully destructible) for each texel of a signed distance field.
        /// Depth is normalised by the deepest texel; the outer <paramref name="edgeFalloff"/> fades out before the
        /// innermost <paramref name="indestructibleCore"/>, which is 0. Texels outside the shape are 255.
        /// </summary>
        public static byte[] BuildDestructibility(float[] signedDepth, float edgeFalloff, float indestructibleCore)
        {
            float maxDepth = 0f;
            foreach (float depth in signedDepth)
                maxDepth = Mathf.Max(maxDepth, depth);

            float coreStart = 1f - Mathf.Clamp01(indestructibleCore);
            float falloff = Mathf.Max(k_MinimumFalloff, Mathf.Clamp01(edgeFalloff));
            var result = new byte[signedDepth.Length];
            for (int i = 0; i < signedDepth.Length; i++)
            {
                if (signedDepth[i] <= 0f || maxDepth <= 0f)
                {
                    result[i] = byte.MaxValue;
                    continue;
                }

                float depth01 = signedDepth[i] / maxDepth;
                float destructibility = Mathf.Clamp01((coreStart - depth01) / falloff);
                result[i] = (byte)Mathf.RoundToInt(destructibility * byte.MaxValue);
            }

            return result;
        }

        /// <summary>Settings a baked map was made with, stored on its importer to tell when it is stale.</summary>
        public static string SettingsKey(DestructionObject destructionObject)
        {
            return SettingsKey(destructionObject.EdgeFalloff, destructionObject.IndestructibleCore);
        }

        /// <summary>Settings key for a map baked with <paramref name="edgeFalloff"/> and <paramref name="indestructibleCore"/>.</summary>
        public static string SettingsKey(float edgeFalloff, float indestructibleCore)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "edgeDepth:{0:R};{1:R}",
                edgeFalloff,
                indestructibleCore);
        }

        /// <summary>The map is missing or was baked with different settings.</summary>
        public static bool IsStale(DestructionObject destructionObject, Texture2D map)
        {
            if (map == null)
                return true;

            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map));
            return importer == null || importer.userData != SettingsKey(destructionObject);
        }

        /// <summary>Bakes the map, writes and imports the PNG, and returns it. Null when the sprite can't be read.</summary>
        public static Texture2D Bake(DestructionObject destructionObject)
        {
            SpriteRenderer spriteRenderer = destructionObject.SpriteRenderer != null
                ? destructionObject.SpriteRenderer
                : destructionObject.GetComponent<SpriteRenderer>();
            Sprite sprite = spriteRenderer != null ? spriteRenderer.sprite : null;
            if (sprite == null)
            {
                Debug.LogWarning("Destruction map bake skipped: no sprite.", destructionObject);
                return null;
            }

            return Bake(sprite, destructionObject.EdgeFalloff, destructionObject.IndestructibleCore, destructionObject);
        }

        /// <summary>
        /// Bakes a map for <paramref name="sprite"/> with the given settings, writes it as
        /// <c>&lt;art&gt;_DestructionMap.png</c> next to the sprite's texture and returns it. Null when the sprite can't be read.
        /// </summary>
        public static Texture2D Bake(Sprite sprite, float edgeFalloff, float indestructibleCore, Object context = null)
        {
            if (sprite == null)
                return null;

            Texture2D source = sprite.texture;
            int textureWidth = source.width;
            int textureHeight = source.height;
            var pixels = new NativeArray<Color32>(textureWidth * textureHeight, Allocator.Temp);
            try
            {
                if (!TexturePixelReader.CopyTo(source, pixels))
                {
                    Debug.LogWarning($"Destruction map bake skipped: could not read '{source.name}'.", context);
                    return null;
                }

                Rect textureRect = sprite.textureRect;
                int rectX = Mathf.RoundToInt(textureRect.x);
                int rectY = Mathf.RoundToInt(textureRect.y);
                int rectWidth = Mathf.RoundToInt(textureRect.width);
                int rectHeight = Mathf.RoundToInt(textureRect.height);

                var solid = new bool[rectWidth * rectHeight];
                for (int y = 0; y < rectHeight; y++)
                {
                    for (int x = 0; x < rectWidth; x++)
                        solid[y * rectWidth + x] = pixels[(rectY + y) * textureWidth + rectX + x].a >= k_AlphaThreshold;
                }

                float[] signedDepth = SpriteDistanceField.Compute(solid, rectWidth, rectHeight);
                byte[] destructibility = BuildDestructibility(signedDepth, edgeFalloff, indestructibleCore);

                var mapPixels = new Color32[textureWidth * textureHeight];
                for (int i = 0; i < mapPixels.Length; i++)
                    mapPixels[i] = new Color32(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
                for (int y = 0; y < rectHeight; y++)
                {
                    for (int x = 0; x < rectWidth; x++)
                    {
                        byte value = destructibility[y * rectWidth + x];
                        mapPixels[(rectY + y) * textureWidth + rectX + x] =
                            new Color32(value, value, value, byte.MaxValue);
                    }
                }

                return WriteMap(SettingsKey(edgeFalloff, indestructibleCore), sprite, textureWidth, textureHeight, mapPixels);
            }
            finally
            {
                pixels.Dispose();
            }
        }

        private static Texture2D WriteMap(
            string settingsKey,
            Sprite sprite,
            int width,
            int height,
            Color32[] mapPixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            byte[] png;
            try
            {
                texture.SetPixels32(mapPixels);
                texture.Apply(false);
                png = texture.EncodeToPNG();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }

            string sourcePath = AssetDatabase.GetAssetPath(sprite.texture);
            string directory = string.IsNullOrEmpty(sourcePath) ? "Assets" : Path.GetDirectoryName(sourcePath);
            string sourceName = string.IsNullOrEmpty(sourcePath) ? sprite.name : Path.GetFileNameWithoutExtension(sourcePath);
            string mapName = sourceName == sprite.name ? sourceName : $"{sourceName}_{sprite.name}";
            string mapPath = $"{directory}/{mapName}_DestructionMap.png".Replace('\\', '/');
            File.WriteAllBytes(mapPath, png);
            AssetDatabase.ImportAsset(mapPath, ImportAssetOptions.ForceSynchronousImport);

            // Readable, uncompressed RGBA32 lets DestructionMap copy the bytes exactly, without a GPU round trip.
            var importer = (TextureImporter)AssetImporter.GetAtPath(mapPath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            importer.isReadable = true;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = Mathf.Max(2048, Mathf.NextPowerOfTwo(Mathf.Max(width, height)));
            importer.userData = settingsKey;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Texture2D>(mapPath);
        }
    }
}
