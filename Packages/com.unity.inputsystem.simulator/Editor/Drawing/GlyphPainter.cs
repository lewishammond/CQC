using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public static class GlyphPainter
    {
        public static void Draw(Painter2D painter, WidgetGlyph glyph, Rect rect, Color color)
        {
            var c = rect.center;
            var r = Mathf.Min(rect.width, rect.height) * 0.38f;
            painter.strokeColor = color;
            painter.fillColor = color;
            painter.lineWidth = Mathf.Max(1.5f, r * 0.22f);
            painter.lineJoin = LineJoin.Round;
            painter.lineCap = LineCap.Round;

            switch (glyph)
            {
                case WidgetGlyph.Cross:
                    Line(painter, c + new Vector2(-r, -r), c + new Vector2(r, r));
                    Line(painter, c + new Vector2(r, -r), c + new Vector2(-r, r));
                    break;
                case WidgetGlyph.Circle:
                    painter.BeginPath();
                    painter.Arc(c, r, 0f, 360f);
                    painter.Stroke();
                    break;
                case WidgetGlyph.Square:
                    Polygon(painter, false, c + new Vector2(-r, -r), c + new Vector2(r, -r), c + new Vector2(r, r), c + new Vector2(-r, r));
                    break;
                case WidgetGlyph.Triangle:
                    Polygon(painter, false, c + new Vector2(0f, -r), c + new Vector2(r, r * 0.75f), c + new Vector2(-r, r * 0.75f));
                    break;
                case WidgetGlyph.ArrowUp:
                    Polygon(painter, true, c + new Vector2(0f, -r), c + new Vector2(r, r * 0.6f), c + new Vector2(-r, r * 0.6f));
                    break;
                case WidgetGlyph.ArrowDown:
                    Polygon(painter, true, c + new Vector2(0f, r), c + new Vector2(-r, -r * 0.6f), c + new Vector2(r, -r * 0.6f));
                    break;
                case WidgetGlyph.ArrowLeft:
                    Polygon(painter, true, c + new Vector2(-r, 0f), c + new Vector2(r * 0.6f, -r), c + new Vector2(r * 0.6f, r));
                    break;
                case WidgetGlyph.ArrowRight:
                    Polygon(painter, true, c + new Vector2(r, 0f), c + new Vector2(-r * 0.6f, r), c + new Vector2(-r * 0.6f, -r));
                    break;
                case WidgetGlyph.Plus:
                    Line(painter, c + new Vector2(-r, 0f), c + new Vector2(r, 0f));
                    Line(painter, c + new Vector2(0f, -r), c + new Vector2(0f, r));
                    break;
                case WidgetGlyph.Minus:
                    Line(painter, c + new Vector2(-r, 0f), c + new Vector2(r, 0f));
                    break;
                case WidgetGlyph.Menu:
                    for (var i = -1; i <= 1; i++)
                        Line(painter, c + new Vector2(-r, i * r * 0.6f), c + new Vector2(r, i * r * 0.6f));
                    break;
                case WidgetGlyph.View:
                    var s = r * 0.7f;
                    Polygon(painter, false, c + new Vector2(-r, -r), c + new Vector2(-r + 2f * s, -r), c + new Vector2(-r + 2f * s, -r + 2f * s), c + new Vector2(-r, -r + 2f * s));
                    Polygon(painter, false, c + new Vector2(r - 2f * s, r - 2f * s), c + new Vector2(r, r - 2f * s), c + new Vector2(r, r), c + new Vector2(r - 2f * s, r));
                    break;
                case WidgetGlyph.Home:
                    Polygon(painter, false, c + new Vector2(0f, -r), c + new Vector2(r, -r * 0.1f), c + new Vector2(r * 0.7f, -r * 0.1f), c + new Vector2(r * 0.7f, r),
                        c + new Vector2(-r * 0.7f, r), c + new Vector2(-r * 0.7f, -r * 0.1f), c + new Vector2(-r, -r * 0.1f));
                    break;
                case WidgetGlyph.Capture:
                    painter.BeginPath();
                    painter.Arc(c, r * 0.55f, 0f, 360f);
                    painter.Stroke();
                    break;
            }
        }

        static void Line(Painter2D painter, Vector2 from, Vector2 to)
        {
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }

        static void Polygon(Painter2D painter, bool fill, params Vector2[] points)
        {
            painter.BeginPath();
            painter.MoveTo(points[0]);
            for (var i = 1; i < points.Length; i++)
                painter.LineTo(points[i]);
            painter.ClosePath();
            if (fill)
                painter.Fill();
            else
                painter.Stroke();
        }
    }
}
