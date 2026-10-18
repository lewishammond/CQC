using System.Collections.Generic;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.UI.Logo.Editor
{
    /// <summary>
    /// Paints the Sector Skirmish logo as pixel art in the arcade damage-number language: chunky 7-row glyphs drawn at
    /// double size, a black outline wrapped round a three-pixel drop extrusion, and banded faces dithered between
    /// palette swatches. The wordmark (the part bullets can hit) and the cyan frame, reticle and ship (decoration) are
    /// separate images on the same pixel grid; <see cref="WordmarkOffset"/> places one inside the other.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal sealed class SectorSkirmishLogoArt
    {
        private const int GlyphScale = 2;
        private const int GlyphRows = 7;
        private const int FaceRows = GlyphRows * GlyphScale;
        private const int Extrude = 3;
        private const int LineGap = 1;
        private const int DecorMarginX = 26;
        private const int DecorMarginBottom = 9;
        private const int ReticleRadius = 11;
        private const int ReticleGap = 4;

        private static readonly Dictionary<char, string> s_Glyphs = new()
        {
            ['S'] = ".####|##...|##...|.###.|...##|...##|####.",
            ['E'] = "#####|##...|##...|####.|##...|##...|#####",
            ['C'] = ".####|##...|##...|##...|##...|##...|.####",
            ['T'] = "######|..##..|..##..|..##..|..##..|..##..|..##..",
            ['O'] = ".#####.|##...##|##...##|##...##|##...##|##...##|.#####.",
            ['R'] = "####.|##.##|##.##|####.|##.##|##.##|##.##",
            ['K'] = "##.##|##.##|####.|###..|####.|##.##|##.##",
            ['I'] = "##|##|##|##|##|##|##",
            ['M'] = "##...##|###.###|#######|##.#.##|##...##|##...##|##...##",
            ['H'] = "##.##|##.##|##.##|#####|##.##|##.##|##.##",
        };

        // Small ship for the reticle, nose up and lit from the left.
        private static readonly string[] s_Ship =
        {
            "....W....",
            "...WIM...",
            "...ICM...",
            "..WICMG..",
            "..IIIMG..",
            ".WIIIMMG.",
            "WI.IMM.MG",
            "I..IMM..G",
            "...N.N...",
            "...C.C...",
        };

        private readonly struct LineStyle
        {
            public readonly string Text;
            public readonly Color32[] Ramp;
            public readonly Color32 Highlight;
            public readonly Color32 DepthNear;
            public readonly Color32 DepthFar;

            public LineStyle(string text, Color[] ramp, Color highlight, Color depthNear, Color depthFar)
            {
                Text = text;
                Ramp = new Color32[ramp.Length];
                for (int i = 0; i < ramp.Length; i++)
                    Ramp[i] = ramp[i];
                Highlight = highlight;
                DepthNear = depthNear;
                DepthFar = depthFar;
            }
        }

        private enum Layer : byte { None, Face, Depth }

        private readonly LineStyle[] m_Lines =
        {
            new("SECTOR",
                new[] { Superficial35Palette.White, Superficial35Palette.Ice, Superficial35Palette.Mist, Superficial35Palette.Gray },
                Superficial35Palette.White, Superficial35Palette.Charcoal, Superficial35Palette.Plum),
            new("SKIRMISH",
                new[] { Superficial35Palette.Yellow, Superficial35Palette.Gold, Superficial35Palette.Orange, Superficial35Palette.Red },
                Superficial35Palette.Blush, Superficial35Palette.Clay, Superficial35Palette.Umber),
        };

        private RectInt[] m_LineRects;
        private Vector2Int m_CrosshairOrigin;

        public PixelCanvas Wordmark { get; private set; }
        public PixelCanvas Decor { get; private set; }

        /// <summary>Bottom-left of the wordmark inside the decoration image, in pixels.</summary>
        public Vector2Int WordmarkOffset { get; private set; }

        /// <summary>The top of the T's crossbar, right of the stem, in wordmark pixels: where the shot lands.</summary>
        public Vector2Int ShotPoint { get; private set; }

        public static SectorSkirmishLogoArt Paint()
        {
            var art = new SectorSkirmishLogoArt();
            art.PaintWordmark();
            art.PaintDecor();
            return art;
        }

        private void PaintWordmark()
        {
            int[] widths = new int[m_Lines.Length];
            int maxWidth = 0;
            for (int i = 0; i < m_Lines.Length; i++)
            {
                widths[i] = LineWidth(m_Lines[i].Text);
                maxWidth = Mathf.Max(maxWidth, widths[i]);
            }

            int lineHeight = FaceRows + Extrude + 2;
            int width = maxWidth + 2;
            int height = lineHeight * m_Lines.Length + LineGap * (m_Lines.Length - 1);

            var layer = new Layer[width * height];
            var owner = new int[width * height];
            var faceRow = new int[width * height];
            var depth = new int[width * height];
            m_LineRects = new RectInt[m_Lines.Length];

            for (int line = 0; line < m_Lines.Length; line++)
            {
                int faceTop = height - 2 - line * (lineHeight + LineGap);
                int x = 1 + (maxWidth - widths[line]) / 2;
                m_LineRects[line] = new RectInt(x - 1, faceTop - FaceRows - Extrude, widths[line] + 2, lineHeight);

                foreach (char letter in m_Lines[line].Text)
                {
                    string[] rows = s_Glyphs[letter].Split('|');
                    if (line == 0 && letter == 'T')
                        ShotPoint = new Vector2Int(x + GlyphScale * 5, height - 1);

                    for (int row = 0; row < rows.Length; row++)
                    for (int col = 0; col < rows[row].Length; col++)
                    {
                        if (rows[row][col] != '#')
                            continue;

                        for (int sy = 0; sy < GlyphScale; sy++)
                        for (int sx = 0; sx < GlyphScale; sx++)
                        {
                            int px = x + col * GlyphScale + sx;
                            int r = row * GlyphScale + sy;
                            int i = (faceTop - r) * width + px;
                            layer[i] = Layer.Face;
                            owner[i] = line;
                            faceRow[i] = r;
                        }
                    }

                    if (line == 0 && letter == 'O')
                        m_CrosshairOrigin = new Vector2Int(x, faceTop);

                    x += rows[0].Length * GlyphScale + GlyphScale;
                }
            }

            // Drop extrusion under every face pixel.
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                if (layer[i] != Layer.Face)
                    continue;

                for (int d = 1; d <= Extrude && y - d >= 0; d++)
                {
                    int j = (y - d) * width + x;
                    if (layer[j] == Layer.Face)
                        break;
                    if (layer[j] == Layer.Depth && depth[j] <= d)
                        continue;
                    layer[j] = Layer.Depth;
                    owner[j] = owner[i];
                    depth[j] = d;
                }
            }

            // One-pixel black outline round face and extrusion together.
            var outline = new bool[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (layer[y * width + x] == Layer.None)
                    outline[y * width + x] = TouchesInk(layer, width, height, x, y);
            }

            Wordmark = new PixelCanvas(width, height);
            Color32 black = Superficial35Palette.Black;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                if (outline[i])
                {
                    Wordmark.Set(x, y, black);
                    continue;
                }

                LineStyle style = m_Lines[owner[i]];
                switch (layer[i])
                {
                    case Layer.Face:
                        bool isTopEdge = y + 1 >= height || layer[i + width] != Layer.Face;
                        Wordmark.Set(x, y, isTopEdge ? style.Highlight : RampColour(style.Ramp, faceRow[i], x, y));
                        break;
                    case Layer.Depth:
                        Wordmark.Set(x, y, depth[i] == 1 ? style.DepthNear : style.DepthFar);
                        break;
                }
            }

            PaintCrosshair();
        }

        private static bool TouchesInk(Layer[] layer, int width, int height, int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < width && ny < height && layer[ny * width + nx] != Layer.None)
                    return true;
            }
            return false;
        }

        private void PaintCrosshair()
        {
            // The O's counter is 3 glyph columns by 5 rows; fill it black and set a two-pixel cyan plus in it.
            int left = m_CrosshairOrigin.x + GlyphScale * 2;
            int top = m_CrosshairOrigin.y - GlyphScale;
            int counterWidth = GlyphScale * 3;
            int counterHeight = GlyphScale * 5;
            Color32 black = Superficial35Palette.Black;
            Color32 cyan = Superficial35Palette.Cyan;
            Color32 mint = Superficial35Palette.Mint;

            for (int y = 0; y < counterHeight; y++)
            for (int x = 0; x < counterWidth; x++)
                Wordmark.Set(left + x, top - y, black);

            int midX = left + counterWidth / 2 - 1;
            int midY = top - counterHeight / 2 + 1;
            for (int y = 1; y < counterHeight - 1; y++)
            {
                Wordmark.Set(midX, top - y, cyan);
                Wordmark.Set(midX + 1, top - y, cyan);
            }
            for (int x = 1; x < counterWidth - 1; x++)
            {
                Wordmark.Set(left + x, midY, cyan);
                Wordmark.Set(left + x, midY - 1, cyan);
            }
            for (int y = 0; y < 2; y++)
            for (int x = 0; x < 2; x++)
                Wordmark.Set(midX + x, midY - y, mint);
        }

        private void PaintDecor()
        {
            int width = Wordmark.Width + DecorMarginX * 2;
            int reticleCentreY = DecorMarginBottom + Wordmark.Height + ReticleGap + ReticleRadius + 1;
            int height = reticleCentreY + ReticleRadius + 7;
            WordmarkOffset = new Vector2Int(DecorMarginX, DecorMarginBottom);
            Decor = new PixelCanvas(width, height);

            int cx = width / 2;
            RectInt top = Offset(m_LineRects[0]);
            RectInt bottom = Offset(m_LineRects[1]);

            Color32 cyan = Superficial35Palette.Cyan;
            Color32 ocean = Superficial35Palette.Ocean;
            Color32 mint = Superficial35Palette.Mint;

            // Circuit frame: out from SECTOR, a stepped corner down past SKIRMISH, then back in under it.
            int railY = top.y + top.height / 2;
            int footY = bottom.y - 4;
            for (int side = -1; side <= 1; side += 2)
            {
                int start = side < 0 ? top.xMin - 3 : top.xMax + 2;
                int outer = side < 0 ? bottom.xMin - 8 : bottom.xMax + 7;
                int inner = cx + side * 20;

                int x = start;
                int y = railY;
                for (; x != outer; x += side)
                    Trace(x, y, cyan, ocean);
                for (int step = 0; step < 4; step++, x += side, y--)
                    Trace(x, y, cyan, ocean);
                for (; y > footY + 3; y--)
                    Trace(x, y, cyan, ocean);
                for (int step = 0; step < 3; step++, x -= side, y--)
                    Trace(x, y, cyan, ocean);
                for (; x != inner; x -= side)
                    Trace(x, y, cyan, ocean);

                Node(start - side, railY, mint);
                Node(inner, footY, mint);
                Node(side < 0 ? top.xMin - 9 : top.xMax + 8, railY + 3, cyan);
            }

            PaintOrnament(cx, footY);
            PaintReticle(cx, reticleCentreY);
        }

        private void PaintOrnament(int cx, int y)
        {
            Color32 orange = Superficial35Palette.Orange;
            Color32 gold = Superficial35Palette.Gold;
            Color32 yellow = Superficial35Palette.Yellow;
            Color32 black = Superficial35Palette.Black;

            for (int x = -14; x <= 14; x++)
            {
                Decor.Set(cx + x, y, Mathf.Abs(x) < 8 ? gold : orange);
                Decor.Set(cx + x, y - 1, black);
            }

            // Pixel star: a diamond with a cross through it.
            for (int dy = -4; dy <= 4; dy++)
            for (int dx = -4; dx <= 4; dx++)
            {
                int d = Mathf.Abs(dx) + Mathf.Abs(dy);
                if (d > 4)
                    continue;
                bool isCross = dx == 0 || dy == 0;
                if (d <= 2 || (isCross && d <= 4))
                    Decor.Set(cx + dx, y + dy, d == 0 ? Superficial35Palette.White : isCross || d <= 1 ? yellow : orange);
                else if (d == 3 && !isCross)
                    Decor.Set(cx + dx, y + dy, black);
            }
        }

        private void PaintReticle(int cx, int cy)
        {
            Color32 cyan = Superficial35Palette.Cyan;
            Color32 ocean = Superficial35Palette.Ocean;

            for (int dy = -ReticleRadius - 1; dy <= ReticleRadius + 1; dy++)
            for (int dx = -ReticleRadius - 1; dx <= ReticleRadius + 1; dx++)
            {
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                if (Mathf.Abs(distance - ReticleRadius) > 0.5f)
                    continue;

                // Leave a gap at each compass point for the ticks.
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                float fromAxis = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90f) * 90f));
                if (fromAxis < 14f)
                    continue;

                Decor.Set(cx + dx, cy + dy, fromAxis < 22f ? ocean : cyan);
            }

            for (int d = ReticleRadius - 2; d <= ReticleRadius + 4; d++)
            {
                Decor.Set(cx, cy + d, cyan);
                Decor.Set(cx - d, cy, cyan);
                Decor.Set(cx + d, cy, cyan);
            }
            for (int d = ReticleRadius - 2; d <= ReticleRadius; d++)
                Decor.Set(cx, cy - d, cyan);

            PaintShip(cx, cy);
        }

        private void PaintShip(int cx, int cy)
        {
            int width = s_Ship[0].Length;
            int left = cx - width / 2;
            int top = cy + s_Ship.Length / 2;
            Color32 black = Superficial35Palette.Black;

            for (int row = -1; row <= s_Ship.Length; row++)
            for (int col = -1; col <= width; col++)
            {
                if (ShipPixel(row, col) == '.' && TouchesHull(row, col))
                    Decor.Set(left + col, top - row, black);
            }

            for (int row = 0; row < s_Ship.Length; row++)
            for (int col = 0; col < width; col++)
            {
                Color? colour = s_Ship[row][col] switch
                {
                    'W' => Superficial35Palette.White,
                    'I' => Superficial35Palette.Ice,
                    'M' => Superficial35Palette.Mist,
                    'G' => Superficial35Palette.Gray,
                    'C' => Superficial35Palette.Cyan,
                    'N' => Superficial35Palette.Mint,
                    _ => null,
                };
                if (colour.HasValue)
                    Decor.Set(left + col, top - row, colour.Value);
            }
        }

        // Engine glow stays unoutlined so it reads as light rather than hull.
        private static bool TouchesHull(int row, int col)
        {
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                char neighbour = ShipPixel(row + dy, col + dx);
                if (neighbour != '.' && neighbour != 'N' && neighbour != 'C')
                    return true;
            }
            return false;
        }

        private static char ShipPixel(int row, int col)
        {
            if (row < 0 || row >= s_Ship.Length || col < 0 || col >= s_Ship[row].Length)
                return '.';
            return s_Ship[row][col];
        }

        private void Trace(int x, int y, Color32 colour, Color32 shadow)
        {
            Decor.Set(x, y, colour);
            if (Decor.Get(x, y - 1).a == 0)
                Decor.Set(x, y - 1, shadow);
        }

        private void Node(int x, int y, Color32 colour)
        {
            Color32 black = Superficial35Palette.Black;
            for (int dy = -2; dy <= 1; dy++)
            for (int dx = -1; dx <= 2; dx++)
                Decor.Set(x + dx, y + dy, black);
            for (int dy = -1; dy <= 0; dy++)
            for (int dx = 0; dx <= 1; dx++)
                Decor.Set(x + dx, y + dy, colour);
        }

        private RectInt Offset(RectInt rect)
        {
            return new RectInt(rect.x + DecorMarginX, rect.y + DecorMarginBottom, rect.width, rect.height);
        }

        private static int LineWidth(string text)
        {
            int width = 0;
            foreach (char letter in text)
                width += s_Glyphs[letter].Split('|')[0].Length * GlyphScale + GlyphScale;
            return width - GlyphScale;
        }

        /// <summary>
        /// Banded face colour down the letter: solid in the middle of each band, checker-dithered where two meet.
        /// </summary>
        private static Color32 RampColour(Color32[] ramp, int row, int x, int y)
        {
            float t = row / (float)(FaceRows - 1) * (ramp.Length - 1);
            int band = Mathf.Min(Mathf.FloorToInt(t), ramp.Length - 2);
            float blend = t - band;
            if (blend < 0.4f)
                return ramp[band];
            if (blend > 0.75f)
                return ramp[band + 1];
            return ((x + y) & 1) == 0 ? ramp[band] : ramp[band + 1];
        }
    }

    internal sealed class PixelCanvas
    {
        public readonly int Width;
        public readonly int Height;
        public readonly Color32[] Pixels;

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new Color32[width * height];
        }

        public void Set(int x, int y, Color32 colour)
        {
            if (x >= 0 && y >= 0 && x < Width && y < Height)
                Pixels[y * Width + x] = colour;
        }

        public Color32 Get(int x, int y)
        {
            return x >= 0 && y >= 0 && x < Width && y < Height ? Pixels[y * Width + x] : default;
        }

        public byte[] EncodePng()
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.SetPixels32(Pixels);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);
            return png;
        }
    }
}
