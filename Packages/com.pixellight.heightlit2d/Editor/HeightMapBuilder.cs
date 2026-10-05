using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PixelLight.HeightLit2D
{
    [Serializable]
    public class HeightMapSettings
    {
        // 0 = pointed cone, 0.5 = hemisphere, 1 = flat-topped pillow.
        [Range(0f, 1f)] public float Roundness = 0.45f;
        // Distance in pixels from the edge to the top of the dome. 0 = auto (deepest point of the silhouette).
        public float DomeRadius;
        [Range(0f, 1f)] public float EdgeHeight;
        [Range(0f, 1f)] public float AlphaThreshold = 0.5f;
        // Relief depth from albedo brightness, as a fraction of the dome height: dark pixels carve in, light pixels stand up.
        [Range(0f, 1f)] public float BumpStrength = 0.5f;
        public bool InvertBumps;
        // Blur radius in pixels for the albedo relief, so single noisy pixels merge into broader lumps and craters.
        [Range(0f, 4f)] public float BumpSoftness = 0.5f;
        // Blur radius in pixels for the dome, which rounds off the creases a distance field leaves along an irregular shape's spine.
        [Range(0f, 4f)] public float DomeSmoothing = 1.5f;
    }

    // Builds a height map purely from an albedo texture: the alpha silhouette sets the dome, the luminance sets the relief.
    public static class HeightMapBuilder
    {
        const float Infinity = 1e20f;

        public static float[] Build(Color32[] albedo, int width, int height, HeightMapSettings settings)
        {
            var count = width * height;
            var inside = new bool[count];
            for (var i = 0; i < count; i++)
                inside[i] = IsInside(albedo[i], settings);

            var distance = DistanceToEdge(inside, width, height);
            var maxDistance = 0f;
            for (var i = 0; i < count; i++)
                maxDistance = Mathf.Max(maxDistance, distance[i]);
            var domeRadius = settings.DomeRadius > 0f ? settings.DomeRadius : maxDistance;

            var meanLuma = 0f;
            var minLuma = 1f;
            var maxLuma = 0f;
            var insideCount = 0;
            var luma = new float[count];
            for (var i = 0; i < count; i++)
            {
                luma[i] = Luma(albedo[i]);
                if (!inside[i])
                    continue;
                meanLuma += luma[i];
                minLuma = Mathf.Min(minLuma, luma[i]);
                maxLuma = Mathf.Max(maxLuma, luma[i]);
                insideCount++;
            }
            meanLuma = insideCount > 0 ? meanLuma / insideCount : 0f;
            // Stretch the art's own brightness range to full relief, so Strength reads as groove depth whatever the palette.
            var lumaScale = maxLuma - minLuma > 1e-4f ? 1f / (maxLuma - minLuma) : 0f;
            luma = BlurInside(luma, inside, width, height, settings.BumpSoftness);

            var exponent = RoundnessExponent(settings.Roundness);
            var bumpSign = settings.InvertBumps ? -1f : 1f;
            var dome = new float[count];
            for (var i = 0; i < count; i++)
            {
                if (!inside[i])
                    continue;
                var d = domeRadius > 0f ? Mathf.Clamp01(distance[i] / domeRadius) : 0f;
                var profile = Mathf.Pow(1f - Mathf.Pow(1f - d, exponent), 1f / exponent);
                dome[i] = Mathf.Lerp(settings.EdgeHeight, 1f, profile);
            }
            dome = BlurInside(dome, inside, width, height, settings.DomeSmoothing);

            var heights = new float[count];
            var peak = 0f;
            for (var i = 0; i < count; i++)
            {
                if (!inside[i])
                    continue;
                var detail = (luma[i] - meanLuma) * lumaScale * settings.BumpStrength * bumpSign;
                heights[i] = Mathf.Max(0f, dome[i] + detail);
                peak = Mathf.Max(peak, heights[i]);
            }

            // Rescale instead of clipping, so bumps on top of the dome do not flatten into a plateau.
            if (peak > 1f)
            {
                for (var i = 0; i < count; i++)
                    heights[i] /= peak;
            }
            return heights;
        }

        public static bool IsInside(Color32 pixel, HeightMapSettings settings) =>
            pixel.a > Mathf.Clamp(Mathf.RoundToInt(settings.AlphaThreshold * 255f), 0, 254);

        // Superellipse exponent: 1 at roundness 0, 2 at 0.5 (true circle), 8 at 1.
        public static float RoundnessExponent(float roundness)
        {
            roundness = Mathf.Clamp01(roundness);
            return roundness <= 0.5f
                ? Mathf.Pow(2f, roundness * 2f)
                : Mathf.Pow(2f, 1f + (roundness - 0.5f) * 4f);
        }

        // Gaussian blur that only averages inside pixels, so the transparent background does not darken the rim.
        static float[] BlurInside(float[] values, bool[] inside, int width, int height, float radius)
        {
            if (radius <= 0.01f)
                return values;

            var reach = Mathf.CeilToInt(radius * 2f);
            var twoSigmaSq = 2f * radius * radius;
            var result = new float[values.Length];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = y * width + x;
                    if (!inside[i])
                        continue;
                    var sum = 0f;
                    var weightSum = 0f;
                    for (var oy = -reach; oy <= reach; oy++)
                    {
                        for (var ox = -reach; ox <= reach; ox++)
                        {
                            var sx = x + ox;
                            var sy = y + oy;
                            if (sx < 0 || sy < 0 || sx >= width || sy >= height || !inside[sy * width + sx])
                                continue;
                            var w = Mathf.Exp(-(ox * ox + oy * oy) / twoSigmaSq);
                            sum += values[sy * width + sx] * w;
                            weightSum += w;
                        }
                    }
                    result[i] = sum / weightSum;
                }
            }
            return result;
        }

        static float Luma(Color32 c) => (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;

        // Exact Euclidean distance from each inside pixel centre to the silhouette edge (Felzenszwalb & Huttenlocher).
        // The texture border counts as outside, so shapes touching the edge still slope down.
        static float[] DistanceToEdge(bool[] inside, int width, int height)
        {
            var paddedWidth = width + 2;
            var paddedHeight = height + 2;
            var grid = new float[paddedWidth * paddedHeight];
            for (var y = 0; y < paddedHeight; y++)
            {
                for (var x = 0; x < paddedWidth; x++)
                {
                    var sx = x - 1;
                    var sy = y - 1;
                    var isInside = sx >= 0 && sy >= 0 && sx < width && sy < height && inside[sy * width + sx];
                    grid[y * paddedWidth + x] = isInside ? Infinity : 0f;
                }
            }

            var longest = Mathf.Max(paddedWidth, paddedHeight);
            var f = new float[longest];
            var d = new float[longest];
            var v = new int[longest];
            var z = new float[longest + 1];

            for (var x = 0; x < paddedWidth; x++)
            {
                for (var y = 0; y < paddedHeight; y++)
                    f[y] = grid[y * paddedWidth + x];
                DistanceTransform1D(f, paddedHeight, d, v, z);
                for (var y = 0; y < paddedHeight; y++)
                    grid[y * paddedWidth + x] = d[y];
            }
            for (var y = 0; y < paddedHeight; y++)
            {
                Array.Copy(grid, y * paddedWidth, f, 0, paddedWidth);
                DistanceTransform1D(f, paddedWidth, d, v, z);
                Array.Copy(d, 0, grid, y * paddedWidth, paddedWidth);
            }

            // Distance between pixel centres, minus half a pixel, gives the distance to the boundary between them.
            var result = new float[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var i = y * width + x;
                    result[i] = inside[i] ? Mathf.Sqrt(grid[(y + 1) * paddedWidth + x + 1]) - 0.5f : 0f;
                }
            }
            return result;
        }

        static void DistanceTransform1D(float[] f, int n, float[] d, int[] v, float[] z)
        {
            var k = 0;
            v[0] = 0;
            z[0] = -Infinity;
            z[1] = Infinity;
            for (var q = 1; q < n; q++)
            {
                var s = Intersection(f, q, v[k]);
                while (s <= z[k])
                {
                    k--;
                    s = Intersection(f, q, v[k]);
                }
                k++;
                v[k] = q;
                z[k] = s;
                z[k + 1] = Infinity;
            }

            k = 0;
            for (var q = 0; q < n; q++)
            {
                while (z[k + 1] < q)
                    k++;
                var offset = q - v[k];
                d[q] = offset * offset + f[v[k]];
            }
        }

        static float Intersection(float[] f, int q, int p) => (f[q] + q * q - (f[p] + p * p)) / (2f * q - 2f * p);

        // Reads the albedo from its source file, so the texture does not need Read/Write enabled.
        public static bool TryReadPixels(Texture2D texture, out Color32[] pixels, out int width, out int height, out string error)
        {
            pixels = null;
            width = height = 0;
            error = null;
            if (texture == null)
            {
                error = "Assign an albedo texture.";
                return false;
            }

            var path = AssetDatabase.GetAssetPath(texture);
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (extension == ".png" || extension == ".jpg" || extension == ".jpeg")
            {
                var loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (loaded.LoadImage(File.ReadAllBytes(path)))
                    {
                        pixels = loaded.GetPixels32();
                        width = loaded.width;
                        height = loaded.height;
                        return true;
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(loaded);
                }
            }

            if (texture.isReadable)
            {
                pixels = texture.GetPixels32();
                width = texture.width;
                height = texture.height;
                return true;
            }

            error = $"Cannot read '{path}'. Use a PNG/JPG or enable Read/Write on the texture.";
            return false;
        }

        public static Texture2D ToTexture(float[] heights, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var pixels = new Color32[heights.Length];
            for (var i = 0; i < heights.Length; i++)
            {
                var h = (byte)Mathf.RoundToInt(Mathf.Clamp01(heights[i]) * 255f);
                pixels[i] = new Color32(h, h, h, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        public static void Save(float[] heights, int width, int height, string path)
        {
            var texture = ToTexture(heights, width, height);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path);
            ConfigureImporter(path, TextureImporterType.Default, false, 100f);
        }

        // Pixel-art import settings shared by albedo sprites and height maps.
        public static void ConfigureImporter(string path, TextureImporterType type, bool sRGB, float pixelsPerUnit)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = type;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.sRGBTexture = sRGB;
            importer.SaveAndReimport();
        }
    }
}
