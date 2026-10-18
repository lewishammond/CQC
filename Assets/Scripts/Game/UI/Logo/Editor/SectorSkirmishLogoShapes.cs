using System.Collections.Generic;
using CQC.Game.UI.Palette;
using Shapes;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.UI.Logo.Editor
{
    /// <summary>
    /// Builds the Sector Skirmish logo out of Shapes components, laid out in whole pixels (local units are pixels;
    /// the caller scales the roots): chunky 7-row arcade glyphs as solid rectangle blocks, each with a black
    /// outline rectangle behind, a one-pixel drop of depth and banded faces with a lit top edge. The frame, reticle,
    /// ship and ornament are a second root on the same grid. <see cref="ShapesRasterizer"/> turns each root into
    /// pixel art.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal sealed class SectorSkirmishLogoShapes
    {
        private const int GlyphScale = 1;
        private const int GlyphRows = 7;
        private const int FaceRows = GlyphRows * GlyphScale;
        private const int Depth = 1;
        private const int LineGap = 1;
        private const int FrameMarginX = 13;
        private const int FrameMarginBottom = 5;
        private const int ReticleRadius = 9;
        private const int ReticleGap = 2;

        private const int OutlineOrder = 0;
        private const int DepthOrder = 1;
        private const int FaceOrder = 2;
        private const int HighlightOrder = 3;
        private const int InlayOrder = 4;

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

        private readonly struct LineStyle
        {
            public readonly string Text;
            public readonly Color[] Bands;
            public readonly Color Highlight;
            public readonly Color Depth;

            public LineStyle(string text, Color[] bands, Color highlight, Color depth)
            {
                Text = text;
                Bands = bands;
                Highlight = highlight;
                Depth = depth;
            }
        }

        /// <summary>Consecutive glyph rows sharing one horizontal run, drawn as a single rectangle.</summary>
        private readonly struct Block
        {
            public readonly int Column;
            public readonly int Width;
            public readonly int FirstRow;
            public readonly int LastRow;

            public Block(int column, int width, int firstRow, int lastRow)
            {
                Column = column;
                Width = width;
                FirstRow = firstRow;
                LastRow = lastRow;
            }
        }

        private readonly LineStyle[] m_Lines =
        {
            new("SECTOR",
                new[] { Superficial35Palette.Mist, Superficial35Palette.Mist, Superficial35Palette.Gray, Superficial35Palette.Charcoal },
                Superficial35Palette.Ice, Superficial35Palette.Plum),
            new("SKIRMISH",
                new[] { Superficial35Palette.Gold, Superficial35Palette.Orange, Superficial35Palette.Red, Superficial35Palette.Wine },
                Superficial35Palette.Yellow, Superficial35Palette.Umber),
        };

        private RectInt[] m_LineRects;

        public Transform Wordmark { get; private set; }
        public Transform Frame { get; private set; }
        public Vector2Int WordmarkSize { get; private set; }
        public Vector2Int FrameSize { get; private set; }

        /// <summary>Bottom-left of the wordmark inside the frame, in pixels.</summary>
        public Vector2Int WordmarkOffset => new(FrameMarginX, FrameMarginBottom);

        /// <summary>The top of the T's crossbar, right of the stem, in wordmark pixels: where the shot lands.</summary>
        public Vector2Int ShotPoint { get; private set; }

        public static SectorSkirmishLogoShapes Build(Transform wordmarkRoot, Transform frameRoot)
        {
            var logo = new SectorSkirmishLogoShapes { Wordmark = wordmarkRoot, Frame = frameRoot };
            logo.BuildWordmark();
            logo.BuildFrame();
            return logo;
        }

        private void BuildWordmark()
        {
            int lineHeight = FaceRows + Depth + 2;
            int maxWidth = 0;
            foreach (LineStyle line in m_Lines)
                maxWidth = Mathf.Max(maxWidth, LineWidth(line.Text));

            WordmarkSize = new Vector2Int(maxWidth + 2, lineHeight * m_Lines.Length + LineGap * (m_Lines.Length - 1));
            m_LineRects = new RectInt[m_Lines.Length];

            for (int line = 0; line < m_Lines.Length; line++)
            {
                LineStyle style = m_Lines[line];
                int width = LineWidth(style.Text);
                // Top pixel row of the letter faces; y grows upwards, one unit per pixel.
                int faceTop = WordmarkSize.y - 2 - line * (lineHeight + LineGap);
                int x = 1 + (maxWidth - width) / 2;
                m_LineRects[line] = new RectInt(x - 1, faceTop - FaceRows - Depth, width + 2, lineHeight);

                var lineRoot = Group(Wordmark, style.Text);
                foreach (char letter in style.Text)
                {
                    string[] rows = s_Glyphs[letter].Split('|');
                    BuildLetter(Group(lineRoot, letter.ToString()), rows, style, x, faceTop);

                    if (line == 0 && letter == 'T')
                        ShotPoint = new Vector2Int(x + GlyphScale * 4, WordmarkSize.y);
                    if (line == 0 && letter == 'O')
                        BuildCrosshair(lineRoot, x + GlyphScale * 2, faceTop - GlyphScale);

                    x += rows[0].Length * GlyphScale + GlyphScale;
                }
            }
        }

        private void BuildLetter(Transform parent, string[] rows, LineStyle style, int left, int faceTop)
        {
            foreach (Block block in Blocks(rows))
            {
                int x = left + block.Column * GlyphScale;
                int width = block.Width * GlyphScale;
                int top = faceTop + 1 - block.FirstRow * GlyphScale;
                int bottom = faceTop + 1 - (block.LastRow + 1) * GlyphScale;

                Rect(parent, "Outline", x - 1, bottom - Depth - 1, width + 2, top - bottom + Depth + 2,
                    Superficial35Palette.Black, OutlineOrder);
                Rect(parent, "Depth", x, bottom - Depth, width, Depth, style.Depth, DepthOrder);

                // Face bands, merged where neighbouring pixel rows share a colour.
                int bandStart = block.FirstRow * GlyphScale;
                int lastFaceRow = (block.LastRow + 1) * GlyphScale - 1;
                for (int row = bandStart; row <= lastFaceRow; row++)
                {
                    Color colour = BandColour(style, row);
                    if (row < lastFaceRow && BandColour(style, row + 1) == colour)
                        continue;
                    Rect(parent, "Face", x, faceTop - row, width, row - bandStart + 1, colour, FaceOrder);
                    bandStart = row + 1;
                }

                // Lit top edge along the letter's first row only; lower blocks stay plain so the small glyphs read.
                for (int column = block.Column; column < block.Column + block.Width; column++)
                {
                    int start = column;
                    while (block.FirstRow == 0 && column < block.Column + block.Width && IsOpenAbove(rows, block.FirstRow, column))
                        column++;
                    if (column > start)
                        Rect(parent, "Highlight", left + start * GlyphScale, top - 1, (column - start) * GlyphScale, 1,
                            style.Highlight, HighlightOrder);
                }
            }
        }

        private void BuildCrosshair(Transform parent, int left, int top)
        {
            // The O's counter is 3 glyph columns by 5 rows: fill it black and set a cyan plus in it, one glyph
            // pixel thick, through the middle column and row.
            const int width = GlyphScale * 3;
            const int height = GlyphScale * 5;
            const int thickness = GlyphScale;
            int midX = left + thickness;
            int midY = top + 1 - thickness * 3;
            var crosshair = Group(parent, "Crosshair");
            Rect(crosshair, "Counter", left, top - height + 1, width, height, Superficial35Palette.Black, OutlineOrder);
            Rect(crosshair, "Vertical", midX, top - height + 1 + thickness, thickness, height - thickness * 2, Superficial35Palette.Ocean, InlayOrder);
            Rect(crosshair, "Horizontal", left, midY, width, thickness, Superficial35Palette.Ocean, InlayOrder);
            Rect(crosshair, "Centre", midX, midY, thickness, thickness, Superficial35Palette.Cyan, InlayOrder + 1);
        }

        private void BuildFrame()
        {
            int width = WordmarkSize.x + FrameMarginX * 2;
            int reticleY = FrameMarginBottom + WordmarkSize.y + ReticleGap + ReticleRadius + 1;
            FrameSize = new Vector2Int(width, reticleY + ReticleRadius + 4);

            int cx = width / 2;
            RectInt top = Offset(m_LineRects[0]);
            RectInt bottom = Offset(m_LineRects[1]);
            int railY = top.y + top.height / 2;
            int footY = bottom.y - 2;

            // Circuit rails: out from SECTOR, a stepped corner down past SKIRMISH, then back in under it.
            var rails = Group(Frame, "Rails");
            for (int side = -1; side <= 1; side += 2)
            {
                int start = side < 0 ? top.xMin - 2 : top.xMax + 1;
                int outer = side < 0 ? bottom.xMin - 4 : bottom.xMax + 3;
                int inner = cx + side * 10;
                var points = new[]
                {
                    new Vector2Int(start, railY),
                    new Vector2Int(outer, railY),
                    new Vector2Int(outer + side * 2, railY - 2),
                    new Vector2Int(outer + side * 2, footY + 1),
                    new Vector2Int(outer + side, footY),
                    new Vector2Int(inner, footY),
                };
                for (int i = 0; i < points.Length - 1; i++)
                {
                    Segment(rails, points[i] + Vector2Int.down, points[i + 1] + Vector2Int.down, Superficial35Palette.Indigo, 0);
                    Segment(rails, points[i], points[i + 1], Superficial35Palette.Ocean, 1);
                }

                Node(rails, start - side, railY, Superficial35Palette.Cyan);
                Node(rails, inner, footY, Superficial35Palette.Cyan);
                Node(rails, side < 0 ? top.xMin - 5 : top.xMax + 4, railY + 2, Superficial35Palette.Ocean);
            }

            BuildOrnament(Group(Frame, "Ornament"), cx, footY);
            BuildReticle(Group(Frame, "Reticle"), cx, reticleY);
        }

        private static void BuildOrnament(Transform parent, int cx, int y)
        {
            Rect(parent, "Shadow", cx - 7, y - 1, 15, 1, Superficial35Palette.Black, 0);
            Rect(parent, "Line", cx - 7, y, 15, 1, Superficial35Palette.Terracotta, 1);
            Rect(parent, "Line Glow", cx - 3, y, 7, 1, Superficial35Palette.Orange, 2);

            // Pixel star: a small cross with a bright core.
            Rect(parent, "Cross Vertical", cx, y - 2, 1, 5, Superficial35Palette.Orange, 4);
            Rect(parent, "Cross Horizontal", cx - 2, y, 5, 1, Superficial35Palette.Orange, 4);
            Rect(parent, "Core", cx, y, 1, 1, Superficial35Palette.Gold, 5);
        }

        private static void BuildReticle(Transform parent, int cx, int cy)
        {
            var centre = new Vector3(cx + 0.5f, cy + 0.5f, 0f);
            for (int quarter = 0; quarter < 4; quarter++)
            {
                var arc = Shape<Disc>(parent, "Arc", Superficial35Palette.Ocean, 0);
                arc.Type = DiscType.Arc;
                arc.Radius = ReticleRadius;
                arc.Thickness = 1f;
                arc.ThicknessSpace = ThicknessSpace.Meters;
                arc.RadiusSpace = ThicknessSpace.Meters;
                arc.ArcEndCaps = ArcEndCap.None;
                float start = quarter * Mathf.PI * 0.5f;
                arc.AngRadiansStart = start + 0.3f;
                arc.AngRadiansEnd = start + Mathf.PI * 0.5f - 0.3f;
                arc.transform.localPosition = centre;
            }

            Rect(parent, "Tick Top", cx, cy + ReticleRadius - 1, 1, 4, Superficial35Palette.Cyan, 0);
            Rect(parent, "Tick Left", cx - ReticleRadius - 2, cy, 4, 1, Superficial35Palette.Cyan, 0);
            Rect(parent, "Tick Right", cx + ReticleRadius - 1, cy, 4, 1, Superficial35Palette.Cyan, 0);
            Rect(parent, "Tick Bottom", cx, cy - ReticleRadius, 1, 2, Superficial35Palette.Cyan, 0);

            BuildShip(Group(parent, "Ship"), centre);
        }

        // Right half of the ship's hull, nose up, from the nose round to the tail centre; the left half mirrors it.
        private static readonly Vector2[] s_ShipHalf =
        {
            new(0f, 6.5f), new(1.5f, 2.5f), new(4.5f, -1.5f), new(4.5f, -4.5f), new(2.5f, -3.5f), new(1.5f, -4.5f), new(0f, -4.5f),
        };

        /// <summary>
        /// A swept dart, nose up: the hull is two polygon halves (lit left, shaded right) with a cyan canopy and
        /// twin engine glow.
        /// </summary>
        private static void BuildShip(Transform parent, Vector3 centre)
        {
            parent.localPosition = centre;
            var right = new List<Vector2>(s_ShipHalf);
            var left = right.ConvertAll(p => new Vector2(-p.x, p.y));

            Polygon(parent, "Hull Left", left, Superficial35Palette.Mist, 0);
            Polygon(parent, "Hull Right", right, Superficial35Palette.Gray, 0);

            // The ship is centred on a pixel centre; whole-pixel details sit on a grid shifted back by half.
            var details = Group(parent, "Details");
            details.localPosition = new Vector3(-0.5f, -0.5f, 0f);
            Rect(details, "Canopy", 0, 1, 1, 2, Superficial35Palette.Cyan, 2);
            Rect(details, "Engine Left", -1, -5, 1, 1, Superficial35Palette.Cyan, 2);
            Rect(details, "Engine Right", 1, -5, 1, 1, Superficial35Palette.Cyan, 2);
        }

        private static void Polygon(Transform parent, string name, List<Vector2> points, Color colour, int order)
        {
            var polygon = Shape<Polygon>(parent, name, colour, order);
            polygon.SetPoints(points);
        }

        private static IEnumerable<Block> Blocks(string[] rows)
        {
            var open = new List<Block>();
            for (int row = 0; row < rows.Length; row++)
            {
                var runs = Runs(rows[row]);
                var next = new List<Block>();
                foreach ((int column, int width) in runs)
                {
                    int match = open.FindIndex(b => b.Column == column && b.Width == width);
                    if (match >= 0)
                    {
                        next.Add(new Block(column, width, open[match].FirstRow, row));
                        open.RemoveAt(match);
                    }
                    else
                    {
                        next.Add(new Block(column, width, row, row));
                    }
                }
                foreach (Block finished in open)
                    yield return finished;
                open = next;
            }
            foreach (Block finished in open)
                yield return finished;
        }

        private static List<(int column, int width)> Runs(string row)
        {
            var runs = new List<(int, int)>();
            for (int column = 0; column < row.Length; column++)
            {
                if (row[column] != '#')
                    continue;
                int start = column;
                while (column < row.Length && row[column] == '#')
                    column++;
                runs.Add((start, column - start));
            }
            return runs;
        }

        private static bool IsOpenAbove(string[] rows, int row, int column)
        {
            return row == 0 || column >= rows[row - 1].Length || rows[row - 1][column] != '#';
        }

        private static Color BandColour(LineStyle style, int faceRow)
        {
            return style.Bands[Mathf.Min(faceRow * style.Bands.Length / FaceRows, style.Bands.Length - 1)];
        }

        private static int LineWidth(string text)
        {
            int width = 0;
            foreach (char letter in text)
                width += s_Glyphs[letter].Split('|')[0].Length * GlyphScale + GlyphScale;
            return width - GlyphScale;
        }

        private RectInt Offset(RectInt rect)
        {
            return new RectInt(rect.x + FrameMarginX, rect.y + FrameMarginBottom, rect.width, rect.height);
        }

        private static void Node(Transform parent, int x, int y, Color colour)
        {
            Rect(parent, "Node Rim", x - 1, y - 1, 3, 3, Superficial35Palette.Black, 2);
            Rect(parent, "Node", x, y, 1, 1, colour, 3);
        }

        /// <summary>A one-pixel line between pixel centres; diagonals rasterise as clean 45° steps.</summary>
        private static void Segment(Transform parent, Vector2Int from, Vector2Int to, Color colour, int order)
        {
            var line = Shape<Line>(parent, "Rail", colour, order);
            line.Start = new Vector3(from.x + 0.5f, from.y + 0.5f, 0f);
            line.End = new Vector3(to.x + 0.5f, to.y + 0.5f, 0f);
            line.Thickness = 1f;
            line.ThicknessSpace = ThicknessSpace.Meters;
            line.EndCaps = LineEndCap.Square;
        }

        private static void Triangle(Transform parent, string name, Vector2 a, Vector2 b, Vector2 c, Color colour, int order)
        {
            var triangle = Shape<Triangle>(parent, name, colour, order);
            triangle.A = a;
            triangle.B = b;
            triangle.C = c;
        }

        private static Rectangle Rect(Transform parent, string name, int x, int y, int width, int height, Color colour, int order)
        {
            var rectangle = Shape<Rectangle>(parent, name, colour, order);
            rectangle.Type = Rectangle.RectangleType.HardSolid;
            rectangle.Pivot = RectPivot.Corner;
            rectangle.Width = width;
            rectangle.Height = height;
            rectangle.transform.localPosition = new Vector3(x, y, 0f);
            return rectangle;
        }

        private static T Shape<T>(Transform parent, string name, Color colour, int order) where T : ShapeRenderer
        {
            var shapeObject = new GameObject(name);
            shapeObject.transform.SetParent(parent, false);
            var shape = shapeObject.AddComponent<T>();
            shape.Color = colour;
            shape.SortingOrder = order;
            return shape;
        }

        private static Transform Group(Transform parent, string name)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }
    }
}
