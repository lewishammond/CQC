using CQC.Game.Props;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// Draws a stand-in pixel sprite from a <see cref="PlaceholderSpec"/>: the outline, a Superficial35 grey ramp lit
    /// from the top left, speckles, and optionally a magenta key-colour top. The same spec always draws the same pixels.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class PlaceholderArt
    {
        /// <summary>The key colour the prop shader replaces with a team colour.</summary>
        public static readonly Color32 KeyColour = new(255, 0, 255, 255);

        private static readonly Color32 s_Outline = Superficial35Palette.Ink;

        /// <summary>Four Superficial35 swatches, dark to light, for <paramref name="colour"/>.</summary>
        public static Color32[] Ramp(PlaceholderColour colour) => colour switch
        {
            PlaceholderColour.Rust => new Color32[] { Superficial35Palette.Clay, Superficial35Palette.Terracotta, Superficial35Palette.Orange, Superficial35Palette.Gold },
            PlaceholderColour.Ice => new Color32[] { Superficial35Palette.Indigo, Superficial35Palette.Ocean, Superficial35Palette.Cyan, Superficial35Palette.Ice },
            PlaceholderColour.Moss => new Color32[] { Superficial35Palette.Teal, Superficial35Palette.Forest, Superficial35Palette.Olive, Superficial35Palette.Lime },
            PlaceholderColour.Steel => new Color32[] { Superficial35Palette.Indigo, Superficial35Palette.Blue, Superficial35Palette.Mist, Superficial35Palette.Ice },
            PlaceholderColour.Signal => new Color32[] { Superficial35Palette.Olive, Superficial35Palette.Lime, Superficial35Palette.Yellow, Superficial35Palette.White },
            PlaceholderColour.Cargo => new Color32[] { Superficial35Palette.Wine, Superficial35Palette.Red, Superficial35Palette.Orange, Superficial35Palette.Apricot },
            PlaceholderColour.Royal => new Color32[] { Superficial35Palette.Purple, Superficial35Palette.Violet, Superficial35Palette.Magenta, Superficial35Palette.Pink },
            _ => new Color32[] { Superficial35Palette.Umber, Superficial35Palette.Clay, Superficial35Palette.Terracotta, Superficial35Palette.Apricot },
        };

        public static Color32[] Draw(PlaceholderSpec spec, out int width, out int height)
        {
            width = spec.WidthPixels;
            height = spec.HeightPixels;
            var inside = new bool[width * height];
            var random = new System.Random(spec.seed);
            float[] lumps = new float[8];
            for (int i = 0; i < lumps.Length; i++)
                lumps[i] = (float)random.NextDouble();

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width * 2f - 1f;
                    float v = (y + 0.5f) / height * 2f - 1f;
                    inside[y * width + x] = IsInside(spec.shape, u, v, width, height, lumps);
                }
            }

            Color32[] ramp = Ramp(spec.colour);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = y * width + x;
                    if (!inside[i])
                        continue;

                    if (IsEdge(inside, x, y, width, height))
                    {
                        pixels[i] = s_Outline;
                        continue;
                    }

                    float u = (x + 0.5f) / width * 2f - 1f;
                    float v = (y + 0.5f) / height * 2f - 1f;
                    if (spec.keyColourTop && v > 0.5f)
                    {
                        pixels[i] = KeyColour;
                        continue;
                    }

                    // Light from the top left, plus a little per-pixel grit so erosion and lighting read clearly.
                    float light = 0.55f + 0.35f * (-u * 0.6f + v * 0.8f);
                    float grit = (Hash(x, y, spec.seed) - 0.5f) * 0.3f;
                    int step = Mathf.Clamp(Mathf.FloorToInt((light + grit) * ramp.Length), 0, ramp.Length - 1);
                    pixels[i] = ramp[step];
                }
            }

            return pixels;
        }

        private static bool IsInside(PlaceholderShape shape, float u, float v, int width, int height, float[] lumps)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            switch (shape)
            {
                case PlaceholderShape.Circle:
                    return r <= 1f;
                case PlaceholderShape.Ring:
                    return r <= 1f && r >= 0.55f;
                case PlaceholderShape.Box:
                    return Mathf.Abs(u) <= 0.96f && Mathf.Abs(v) <= 0.96f;
                case PlaceholderShape.Capsule:
                {
                    // Rounded ends along the longer side, measured in pixels so the ends stay round at any aspect.
                    float px = u * width * 0.5f, py = v * height * 0.5f;
                    bool wide = width >= height;
                    float halfLength = Mathf.Abs(width - height) * 0.5f;
                    float capRadius = Mathf.Min(width, height) * 0.5f;
                    float along = wide ? px : py, across = wide ? py : px;
                    float clamped = Mathf.Clamp(along, -halfLength, halfLength);
                    float dx = along - clamped;
                    return dx * dx + across * across <= capRadius * capRadius;
                }
                default:
                {
                    float angle = Mathf.Atan2(v, u);
                    float edge = 0.8f;
                    for (int k = 0; k < 4; k++)
                        edge += lumps[k] * 0.07f * Mathf.Sin((k + 2) * angle + lumps[k + 4] * Mathf.PI * 2f);
                    return r <= edge;
                }
            }
        }

        private static bool IsEdge(bool[] inside, int x, int y, int width, int height)
        {
            return !Get(inside, x - 1, y, width, height) || !Get(inside, x + 1, y, width, height) ||
                   !Get(inside, x, y - 1, width, height) || !Get(inside, x, y + 1, width, height);
        }

        private static bool Get(bool[] inside, int x, int y, int width, int height) =>
            x >= 0 && y >= 0 && x < width && y < height && inside[y * width + x];

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h ^ (h >> 16)) / (float)uint.MaxValue;
            }
        }
    }
}
