using System.Collections.Generic;
using System.IO;
using CQC.Game.Arena;
using CQC.Game.Maps;
using CQC.Game.Props;
using CQC.Game.ShipSpawner;
using CQC.Game.UI.Palette;
using PixelLight.HeightLit2D;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Levels.Editor
{
    /// <summary>
    /// Draws a level's map-select preview from its actual layout, in the style of the hand-made placeholders: a
    /// posterised nebula in the map's theme colour, the arena ring, spawner rings, objective zones and the props'
    /// own sprites. Plain code drawing into a 480×270 Superficial35 image, so the same level always gives the same
    /// picture.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class LevelPreviewRenderer
    {
        public const int Width = 480;
        public const int Height = 270;
        public const string OutputFolder = "Assets/Art/Maps";

        /// <summary>Props are drawn this much bigger than true scale so they read in a thumbnail.</summary>
        private const float PropExaggeration = 2.2f;
        private const int MinimumPropPixels = 6;

        private static readonly Vector2Int[] s_Neighbours = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

        /// <summary>Renders <paramref name="root"/>'s level with <paramref name="theme"/> as the nebula colour.</summary>
        public static Color32[] Render(LevelRoot root, Color theme, int seed)
        {
            var pixels = new Color32[Width * Height];
            ArenaBounds arena = root.Arena;
            Vector2 centre = arena != null ? arena.Center : (Vector2)root.transform.position;
            float radius = arena != null ? arena.Radius : 40f;
            float scale = Height * 0.47f / radius; // the arena fills the height, like the hand-made previews

            // Background stays dark and low-contrast so the layout on top reads at thumbnail size.
            DrawNebula(pixels, theme, seed);
            DrawStars(pixels, seed);
            if (arena != null)
            {
                Vector2 arenaCentre = ToPixel(centre, centre, scale);
                DrawCircle(pixels, arenaCentre, radius * scale + 1f, Superficial35Palette.Black, 1, 0);
                DrawCircle(pixels, arenaCentre, radius * scale, Lighten(theme, 0.6f), 2, 0);
            }

            var markers = new List<LevelMarker>();
            root.GetMarkers(markers, false);
            foreach (LevelMarker marker in markers)
                DrawZone(pixels, ToPixel(marker.Position, centre, scale), Mathf.Max(7f, marker.Radius * scale),
                    Superficial35PaletteUtility.Nearest(LevelMarkerColour(marker.Role)));

            var props = new List<LevelProp>();
            root.GetProps(props, false);
            var cache = new Dictionary<Texture2D, Color32[]>();
            foreach (LevelProp prop in props)
                DrawProp(pixels, prop, centre, scale, cache);

            var spawners = new List<StartingSpawner>();
            root.GetSpawners(spawners, false);
            foreach (StartingSpawner spawner in spawners)
                DrawSpawner(pixels, ToPixel(spawner.Position, centre, scale), spawner.transform.right, spawner.StartingId);

            return pixels;
        }

        /// <summary>Player colours for spawner arrows, by starting id 1–8.</summary>
        private static readonly Color[] s_PlayerColours =
        {
            Superficial35Palette.Cyan, Superficial35Palette.Red, Superficial35Palette.Green, Superficial35Palette.Gold,
            Superficial35Palette.Petal, Superficial35Palette.Orange, Superficial35Palette.Mint, Superficial35Palette.Pink,
        };

        // A filled ship arrow in the player's colour with a white rim, pointing where the ship will face.
        private static void DrawSpawner(Color32[] pixels, Vector2 centre, Vector2 facing, int playerId)
        {
            Color32 fill = s_PlayerColours[Mathf.Clamp(playerId - 1, 0, s_PlayerColours.Length - 1)];
            Vector2 forward = facing.sqrMagnitude > 1e-6f ? facing.normalized : Vector2.up;
            Vector2 side = new(-forward.y, forward.x);
            Vector2 tip = centre + forward * 8f, left = centre - forward * 6f + side * 6f, right = centre - forward * 6f - side * 6f;
            Vector2 notch = centre - forward * 2.5f;

            FillTriangle(pixels, tip, left, notch, Superficial35Palette.Black, 1.5f);
            FillTriangle(pixels, tip, notch, right, Superficial35Palette.Black, 1.5f);
            FillTriangle(pixels, tip, left, notch, Superficial35Palette.White, 0.7f);
            FillTriangle(pixels, tip, notch, right, Superficial35Palette.White, 0.7f);
            FillTriangle(pixels, tip, left, notch, fill, 0f);
            FillTriangle(pixels, tip, notch, right, fill, 0f);
        }

        // A checker-dithered disc in the zone colour inside a thick ring, so the zone reads without hiding the props.
        private static void DrawZone(Color32[] pixels, Vector2 centre, float radius, Color32 colour)
        {
            int r = Mathf.CeilToInt(radius);
            for (int y = -r; y <= r; y++)
            {
                for (int x = -r; x <= r; x++)
                {
                    if (x * x + y * y > radius * radius)
                        continue;
                    int px = Mathf.RoundToInt(centre.x) + x, py = Mathf.RoundToInt(centre.y) + y;
                    if (((px + py) & 1) == 0)
                        Plot(pixels, px, py, colour);
                }
            }

            DrawCircle(pixels, centre, radius + 1f, Superficial35Palette.Black, 1, 0);
            DrawCircle(pixels, centre, radius, colour, 2, 0);
        }

        /// <summary>Fills a triangle grown by <paramref name="grow"/> pixels (used to draw rims under it).</summary>
        private static void FillTriangle(Color32[] pixels, Vector2 a, Vector2 b, Vector2 c, Color32 colour, float grow)
        {
            int minX = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) - grow - 1f);
            int maxX = Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) + grow + 1f);
            int minY = Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) - grow - 1f);
            int maxY = Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) + grow + 1f);
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    if (DistanceOutside(p, a, b, c) <= grow)
                        Plot(pixels, x, y, colour);
                }
            }
        }

        // 0 inside the triangle, else the distance to its nearest edge.
        private static float DistanceOutside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            bool hasNegative = d1 < 0 || d2 < 0 || d3 < 0, hasPositive = d1 > 0 || d2 > 0 || d3 > 0;
            if (!(hasNegative && hasPositive))
                return 0f;
            return Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>
        /// Renders the level and saves it as <c>Assets/Art/Maps/&lt;variant&gt;_Preview.png</c>, then sets it as the
        /// variant's preview (and the map's, if the map has none). Returns the sprite.
        /// </summary>
        public static Sprite RenderToAsset(LevelRoot root, MapVariant variant)
        {
            Color theme = variant.Map != null ? variant.Map.ThemeColor : Superficial35Palette.Cyan;
            Color32[] pixels = Render(root, theme, variant.name.GetHashCode());

            Directory.CreateDirectory(OutputFolder);
            string path = $"{OutputFolder}/{variant.name}_Preview.png";
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            try
            {
                texture.SetPixels32(pixels);
                texture.Apply(false);
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);

            var serializedVariant = new SerializedObject(variant);
            serializedVariant.FindProperty("previewOverride").objectReferenceValue = sprite;
            serializedVariant.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(variant);

            if (variant.Map != null && variant.Map.Preview == null)
            {
                var serializedMap = new SerializedObject(variant.Map);
                serializedMap.FindProperty("preview").objectReferenceValue = sprite;
                serializedMap.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(variant.Map);
            }

            return sprite;
        }

        private static Vector2 ToPixel(Vector2 world, Vector2 centre, float scale) =>
            new(Width * 0.5f + (world.x - centre.x) * scale, Height * 0.5f + (world.y - centre.y) * scale);

        // Soft blobs of the theme colour in three posterised bands over a dark base, like the placeholder previews.
        private static void DrawNebula(Color32[] pixels, Color theme, int seed)
        {
            Color32[] bands =
            {
                Superficial35Palette.Black,
                Superficial35Palette.Ink,
                Superficial35Palette.Ink,
                Superficial35PaletteUtility.Nearest(Color.Lerp(Superficial35Palette.Ink, theme, 0.35f)),
            };

            float offsetX = (seed & 0xFF) * 0.37f, offsetY = ((seed >> 8) & 0xFF) * 0.53f;
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    float u = x / 170f + offsetX, v = y / 170f + offsetY;
                    float n = Mathf.PerlinNoise(u, v) * 0.75f + Mathf.PerlinNoise(u * 2.7f, v * 2.7f) * 0.25f;
                    int band = n < 0.45f ? 0 : n < 0.58f ? 1 : n < 0.68f ? 2 : 3;
                    pixels[y * Width + x] = bands[band];
                }
            }
        }

        private static void DrawStars(Color32[] pixels, int seed)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < 70; i++)
                Plot(pixels, random.Next(Width), random.Next(Height), i % 5 == 0 ? Superficial35Palette.Mist : Superficial35Palette.Charcoal);
        }

        // Each prop's own sprite, turned and flipped like in the level, with a dark rim so it reads on the nebula.
        private static void DrawProp(Color32[] pixels, LevelProp prop, Vector2 centre, float scale, Dictionary<Texture2D, Color32[]> cache)
        {
            Sprite sprite = prop.Sprite;
            if (sprite == null || !TryGetPixels(sprite.texture, cache, out Color32[] source))
                return;

            float pixelsPerWorld = scale * PropExaggeration;
            float spriteWorldSize = Mathf.Max(sprite.rect.width, sprite.rect.height) / sprite.pixelsPerUnit;
            pixelsPerWorld = Mathf.Max(pixelsPerWorld, MinimumPropPixels / Mathf.Max(spriteWorldSize, 0.01f));

            Vector2 origin = ToPixel(prop.transform.position, centre, scale);
            float angle = -prop.transform.eulerAngles.z * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            float reach = spriteWorldSize * pixelsPerWorld * 0.75f + 1f;
            Color32 key = prop.KeyColour;
            Color32 rim = Superficial35Palette.Black;
            bool usesKey = prop.UsesKeyColour;
            int textureWidth = sprite.texture.width;
            Rect rect = sprite.rect;

            var drawn = new List<Vector2Int>();
            for (int y = Mathf.FloorToInt(origin.y - reach); y <= Mathf.CeilToInt(origin.y + reach); y++)
            {
                for (int x = Mathf.FloorToInt(origin.x - reach); x <= Mathf.CeilToInt(origin.x + reach); x++)
                {
                    // Preview pixel → prop-local world units → sprite pixel.
                    float dx = (x + 0.5f - origin.x) / pixelsPerWorld, dy = (y + 0.5f - origin.y) / pixelsPerWorld;
                    float lx = dx * cos - dy * sin, ly = dx * sin + dy * cos;
                    if (prop.Flip)
                        lx = -lx;
                    int sx = Mathf.FloorToInt(sprite.pivot.x + lx * sprite.pixelsPerUnit);
                    int sy = Mathf.FloorToInt(sprite.pivot.y + ly * sprite.pixelsPerUnit);
                    if (sx < 0 || sy < 0 || sx >= rect.width || sy >= rect.height)
                        continue;

                    Color32 colour = source[(Mathf.FloorToInt(rect.y) + sy) * textureWidth + Mathf.FloorToInt(rect.x) + sx];
                    if (colour.a < 128)
                        continue;
                    if (usesKey && colour.r == 255 && colour.g == 0 && colour.b == 255)
                        colour = key;
                    Plot(pixels, x, y, Superficial35PaletteUtility.Nearest(colour));
                    drawn.Add(new Vector2Int(x, y));
                }
            }

            var filled = new HashSet<Vector2Int>(drawn);
            foreach (Vector2Int point in drawn)
            {
                foreach (Vector2Int step in s_Neighbours)
                {
                    Vector2Int next = point + step;
                    if (!filled.Contains(next))
                        Plot(pixels, next.x, next.y, rim);
                }
            }
        }

        private static bool TryGetPixels(Texture2D texture, Dictionary<Texture2D, Color32[]> cache, out Color32[] pixels)
        {
            if (cache.TryGetValue(texture, out pixels))
                return pixels != null;
            HeightMapBuilder.TryReadPixels(texture, out pixels, out _, out _, out _);
            cache[texture] = pixels;
            return pixels != null;
        }

        /// <summary>A 1-pixel circle; <paramref name="dash"/> above 0 leaves gaps every that many pixels.</summary>
        private static void DrawCircle(Color32[] pixels, Vector2 centre, float radius, Color32 colour, int thickness, int dash)
        {
            int steps = Mathf.Max(16, Mathf.CeilToInt(radius * Mathf.PI * 2f));
            for (int i = 0; i < steps; i++)
            {
                if (dash > 0 && (i / dash) % 2 == 1)
                    continue;
                float angle = i * Mathf.PI * 2f / steps;
                for (int t = 0; t < thickness; t++)
                {
                    float r = radius - t;
                    Plot(pixels, Mathf.RoundToInt(centre.x + Mathf.Cos(angle) * r), Mathf.RoundToInt(centre.y + Mathf.Sin(angle) * r), colour);
                }
            }
        }

        private static void Plot(Color32[] pixels, int x, int y, Color32 colour)
        {
            if (x >= 0 && y >= 0 && x < Width && y < Height)
                pixels[y * Width + x] = colour;
        }

        private static Color32 Lighten(Color theme, float amount) =>
            Superficial35PaletteUtility.Nearest(Color.Lerp(theme, Superficial35Palette.Ice, amount));

        private static Color LevelMarkerColour(LevelMarkerRole role) => role switch
        {
            LevelMarkerRole.ObjectiveZone => Superficial35Palette.Gold,
            LevelMarkerRole.Checkpoint => Superficial35Palette.Cyan,
            LevelMarkerRole.FlagBase => Superficial35Palette.Red,
            _ => Superficial35Palette.Mist,
        };
    }
}
