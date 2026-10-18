using System.Collections.Generic;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Editor
{
    /// <summary>A line series for <see cref="ShipFlightGraph"/>.</summary>
    internal readonly struct GraphSeries
    {
        public readonly string Label;
        public readonly IReadOnlyList<Vector2> Points;
        public readonly Color Colour;
        public readonly float Width;
        public readonly bool Dotted;

        public GraphSeries(string label, IReadOnlyList<Vector2> points, Color colour, float width = 2f, bool dotted = false)
        {
            Label = label;
            Points = points;
            Colour = colour;
            Width = width;
            Dotted = dotted;
        }
    }

    /// <summary>A horizontal or vertical guide line, e.g. a designer target.</summary>
    internal readonly struct GraphMarker
    {
        public readonly string Label;
        public readonly float Value;
        public readonly bool Vertical;
        public readonly Color Colour;

        public GraphMarker(string label, float value, bool vertical, Color colour)
        {
            Label = label;
            Value = value;
            Vertical = vertical;
            Colour = colour;
        }
    }

    /// <summary>A shaded vertical zone between two x values, labelled at the top of the plot.</summary>
    internal readonly struct GraphBand
    {
        public readonly string Label;
        public readonly float From;
        public readonly float To;
        public readonly Color Colour;

        public GraphBand(string label, float from, float to, Color colour)
        {
            Label = label;
            From = from;
            To = to;
            Colour = colour;
        }
    }

    /// <summary>Lightweight IMGUI line chart with axes, guides, a legend and a hover cursor readout.</summary>
    [AutoStaticsCleanup]
    internal static partial class ShipFlightGraph
    {
        private static readonly Vector3[] s_Line = new Vector3[2];
        private static readonly List<Vector3> s_Polyline = new();
        private static GUIStyle s_Tiny;

        public static void Draw(Rect rect, string title, string xUnit, string yUnit, Rect range,
            IReadOnlyList<GraphSeries> series, IReadOnlyList<GraphMarker> markers = null, bool equalAspect = false,
            IReadOnlyList<GraphBand> bands = null)
        {
            s_Tiny ??= new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Superficial35Palette.Mist } };

            EditorGUI.DrawRect(rect, Superficial35Palette.Ink);
            var plot = new Rect(rect.x + 34f, rect.y + 16f, rect.width - 42f, rect.height - 30f);
            if (plot.width < 20f || plot.height < 20f)
                return;

            if (equalAspect)
                range = FitAspect(range, plot);

            GUI.Label(new Rect(rect.x + 4f, rect.y, rect.width, 16f), title, EditorStyles.miniBoldLabel);
            if (bands != null)
            {
                foreach (GraphBand band in bands)
                    DrawBand(plot, range, band);
            }

            DrawGrid(plot, range, xUnit, yUnit);

            if (markers != null)
            {
                foreach (GraphMarker marker in markers)
                    DrawMarker(plot, range, marker);
            }

            Handles.BeginGUI();
            foreach (GraphSeries line in series)
                DrawSeries(plot, range, line);
            Handles.EndGUI();

            DrawLegend(rect, series);
            DrawHover(plot, range, series, xUnit, yUnit);
        }

        public static Rect Bounds(IReadOnlyList<GraphSeries> series, Rect fallback, float padding = 0.08f)
        {
            bool any = false;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (GraphSeries line in series)
            {
                if (line.Points == null)
                    continue;
                foreach (Vector2 point in line.Points)
                {
                    any = true;
                    minX = Mathf.Min(minX, point.x);
                    minY = Mathf.Min(minY, point.y);
                    maxX = Mathf.Max(maxX, point.x);
                    maxY = Mathf.Max(maxY, point.y);
                }
            }

            if (!any)
                return fallback;

            float padX = Mathf.Max(0.01f, (maxX - minX) * padding);
            float padY = Mathf.Max(0.01f, (maxY - minY) * padding);
            return Rect.MinMaxRect(minX - padX, minY - padY, maxX + padX, maxY + padY);
        }

        private static Rect FitAspect(Rect range, Rect plot)
        {
            float unitsPerPixel = Mathf.Max(range.width / plot.width, range.height / plot.height);
            Vector2 centre = range.center;
            var size = new Vector2(plot.width * unitsPerPixel, plot.height * unitsPerPixel);
            return new Rect(centre - size * 0.5f, size);
        }

        private static Vector2 ToScreen(Rect plot, Rect range, Vector2 value)
        {
            float x = Mathf.LerpUnclamped(plot.xMin, plot.xMax, (value.x - range.xMin) / Mathf.Max(0.0001f, range.width));
            float y = Mathf.LerpUnclamped(plot.yMax, plot.yMin, (value.y - range.yMin) / Mathf.Max(0.0001f, range.height));
            return new Vector2(x, y);
        }

        private static Vector2 FromScreen(Rect plot, Rect range, Vector2 screen)
        {
            float x = Mathf.Lerp(range.xMin, range.xMax, Mathf.InverseLerp(plot.xMin, plot.xMax, screen.x));
            float y = Mathf.Lerp(range.yMin, range.yMax, Mathf.InverseLerp(plot.yMax, plot.yMin, screen.y));
            return new Vector2(x, y);
        }

        private static void DrawGrid(Rect plot, Rect range, string xUnit, string yUnit)
        {
            Color grid = Superficial35Palette.Plum;
            float xStep = NiceStep(range.width / 5f);
            float yStep = NiceStep(range.height / 4f);

            for (float x = Mathf.Ceil(range.xMin / xStep) * xStep; x <= range.xMax; x += xStep)
            {
                float sx = ToScreen(plot, range, new Vector2(x, 0f)).x;
                EditorGUI.DrawRect(new Rect(sx, plot.yMin, 1f, plot.height), grid);
                GUI.Label(new Rect(sx - 20f, plot.yMax, 40f, 14f), Format(x) + xUnit, s_Tiny);
            }

            for (float y = Mathf.Ceil(range.yMin / yStep) * yStep; y <= range.yMax; y += yStep)
            {
                float sy = ToScreen(plot, range, new Vector2(0f, y)).y;
                EditorGUI.DrawRect(new Rect(plot.xMin, sy, plot.width, 1f), grid);
                GUI.Label(new Rect(plot.xMin - 34f, sy - 7f, 32f, 14f), Format(y), s_Tiny);
            }

            GUI.Label(new Rect(plot.xMin - 34f, plot.yMin - 14f, 40f, 14f), yUnit, s_Tiny);
        }

        private static void DrawMarker(Rect plot, Rect range, GraphMarker marker)
        {
            Color colour = marker.Colour;
            colour.a = 0.8f;
            if (marker.Vertical)
            {
                if (marker.Value < range.xMin || marker.Value > range.xMax)
                    return;
                float sx = ToScreen(plot, range, new Vector2(marker.Value, 0f)).x;
                EditorGUI.DrawRect(new Rect(sx, plot.yMin, 1f, plot.height), colour);
                GUI.Label(new Rect(sx + 2f, plot.yMin, 120f, 14f), marker.Label, s_Tiny);
            }
            else
            {
                if (marker.Value < range.yMin || marker.Value > range.yMax)
                    return;
                float sy = ToScreen(plot, range, new Vector2(0f, marker.Value)).y;
                EditorGUI.DrawRect(new Rect(plot.xMin, sy, plot.width, 1f), colour);
                GUI.Label(new Rect(plot.xMax - 120f, sy - 14f, 120f, 14f), marker.Label, s_Tiny);
            }
        }

        private static void DrawBand(Rect plot, Rect range, GraphBand band)
        {
            float from = Mathf.Clamp(ToScreen(plot, range, new Vector2(band.From, 0f)).x, plot.xMin, plot.xMax);
            float to = Mathf.Clamp(ToScreen(plot, range, new Vector2(band.To, 0f)).x, plot.xMin, plot.xMax);
            if (to - from < 1f)
                return;

            Color colour = band.Colour;
            colour.a = 0.18f;
            EditorGUI.DrawRect(new Rect(from, plot.yMin, to - from, plot.height), colour);
            float width = s_Tiny.CalcSize(new GUIContent(band.Label)).x;
            if (width < to - from - 4f)
                GUI.Label(new Rect((from + to - width) * 0.5f, plot.yMin + 2f, width + 4f, 14f), band.Label, s_Tiny);
        }

        private static void DrawSeries(Rect plot, Rect range, GraphSeries line)
        {
            if (line.Points == null || line.Points.Count < 2)
                return;

            Handles.color = line.Colour;
            if (line.Dotted)
            {
                for (int i = 0; i < line.Points.Count; i += 2)
                {
                    Vector2 p = ToScreen(plot, range, line.Points[i]);
                    if (plot.Contains(p))
                        EditorGUI.DrawRect(new Rect(p.x - 1.5f, p.y - 1.5f, 3f, 3f), line.Colour);
                }

                return;
            }

            s_Polyline.Clear();
            foreach (Vector2 point in line.Points)
            {
                Vector2 p = ToScreen(plot, range, point);
                p.x = Mathf.Clamp(p.x, plot.xMin, plot.xMax);
                p.y = Mathf.Clamp(p.y, plot.yMin, plot.yMax);
                s_Polyline.Add(p);
            }

            Handles.DrawAAPolyLine(line.Width, s_Polyline.ToArray());
        }

        private static void DrawLegend(Rect rect, IReadOnlyList<GraphSeries> series)
        {
            float x = rect.xMax - 8f;
            for (int i = series.Count - 1; i >= 0; i--)
            {
                GraphSeries line = series[i];
                if (string.IsNullOrEmpty(line.Label))
                    continue;
                float width = s_Tiny.CalcSize(new GUIContent(line.Label)).x;
                x -= width + 14f;
                EditorGUI.DrawRect(new Rect(x, rect.y + 6f, 8f, 3f), line.Colour);
                GUI.Label(new Rect(x + 10f, rect.y + 1f, width + 4f, 14f), line.Label, s_Tiny);
            }
        }

        private static void DrawHover(Rect plot, Rect range, IReadOnlyList<GraphSeries> series, string xUnit, string yUnit)
        {
            Vector2 mouse = Event.current.mousePosition;
            if (!plot.Contains(mouse))
                return;

            float x = FromScreen(plot, range, mouse).x;
            EditorGUI.DrawRect(new Rect(mouse.x, plot.yMin, 1f, plot.height), Superficial35Palette.Charcoal);

            string text = Format(x) + xUnit;
            foreach (GraphSeries line in series)
            {
                if (line.Points == null || line.Points.Count == 0)
                    continue;
                text += $"\n{line.Label}: {Format(Interpolate(line.Points, x))}{yUnit}";
            }

            var size = s_Tiny.CalcSize(new GUIContent(text));
            var box = new Rect(Mathf.Min(mouse.x + 8f, plot.xMax - size.x - 8f), plot.yMin + 4f, size.x + 8f, size.y + 4f);
            EditorGUI.DrawRect(box, Superficial35Palette.Black);
            GUI.Label(new Rect(box.x + 4f, box.y + 2f, size.x, size.y), text, s_Tiny);

            if (Event.current.type == EventType.MouseMove)
                HandleUtility.Repaint();
        }

        private static float Interpolate(IReadOnlyList<Vector2> points, float x)
        {
            if (x <= points[0].x)
                return points[0].y;
            for (int i = 1; i < points.Count; i++)
            {
                if (points[i].x >= x)
                    return Mathf.Lerp(points[i - 1].y, points[i].y, Mathf.InverseLerp(points[i - 1].x, points[i].x, x));
            }

            return points[points.Count - 1].y;
        }

        private static float NiceStep(float raw)
        {
            if (raw <= 0f)
                return 1f;
            float magnitude = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(raw)));
            float normalised = raw / magnitude;
            float nice = normalised < 1.5f ? 1f : normalised < 3.5f ? 2f : normalised < 7.5f ? 5f : 10f;
            return nice * magnitude;
        }

        private static string Format(float value) => Mathf.Abs(value) >= 100f ? value.ToString("0") : value.ToString("0.##");
    }
}
