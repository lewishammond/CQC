using System;
using System.Collections.Generic;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CQC.Game.AI.Utility.Curves.Editor
{
    /// <summary>
    /// Draws any <see cref="IResponseCurve"/> as a chart: the raw value along the bottom in its own units, the score
    /// 0..1 up the side. Hovering reads off a point. With <see cref="EditPoints"/>, a <see cref="PointsResponseCurve"/>
    /// edits like an AnimationCurve: drag points, drag the selected point's handles to set its slope, double-click to
    /// add, right-click for Smooth / Flat / Linear / Broken / Delete.
    /// </summary>
    public sealed class ResponseCurveView : VisualElement
    {
        private const int Samples = 96;
        private const float HandleRadius = 5f;
        private const float TangentLength = 40f;
        /// <summary>The curve line; matches the Utility AI graph's Value colour.</summary>
        public static readonly Color CurveColor = Superficial35Palette.Cyan;

        private readonly bool m_Compact;
        private readonly VisualElement m_Labels = new() { pickingMode = PickingMode.Ignore };
        private readonly Label m_Readout = new() { pickingMode = PickingMode.Ignore };
        private readonly List<Label> m_LabelPool = new();
        private int m_LabelsUsed;

        private IResponseCurve m_Curve;
        private string m_AxisLabel = "Value";
        private string m_Unit;
        private float? m_Hover;
        private float? m_Live;
        private int m_Selected = -1;
        private Drag m_Drag;
        // Axes hold still while a point is dragged, so moving an end point doesn't rescale under the pointer.
        private (float, float)? m_FrozenX, m_FrozenY;

        /// <summary>Raised after the user moves, adds or removes a point, or changes a slope.</summary>
        public event Action PointsChanged;

        /// <summary>Raised when the chart is double-clicked while it shows a curve that isn't points.</summary>
        public event Action DoubleClickedShape;

        /// <summary>Raised when a different point is selected (or none).</summary>
        public event Action SelectionChanged;

        /// <summary>The selected point of a <see cref="PointsResponseCurve"/>, or -1.</summary>
        public int SelectedIndex
        {
            get => m_Curve is PointsResponseCurve points && m_Selected < points.Points.length ? m_Selected : -1;
            set { Select(value); Refresh(); }
        }

        /// <param name="compact">A small preview: fewer ticks, no axis titles, no hover readout.</param>
        public ResponseCurveView(bool compact)
        {
            m_Compact = compact;
            style.flexGrow = 1f;
            style.minHeight = compact ? 64f : 220f;
            style.backgroundColor = Superficial35Palette.Ink;
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 4f;
            style.overflow = Overflow.Hidden;

            m_Labels.style.position = Position.Absolute;
            m_Labels.style.left = m_Labels.style.top = m_Labels.style.right = m_Labels.style.bottom = 0f;
            Add(m_Labels);
            m_Readout.style.position = Position.Absolute;
            m_Readout.style.right = 6f;
            m_Readout.style.top = 4f;
            m_Readout.style.color = Superficial35Palette.Text;
            m_Readout.style.fontSize = 11f;
            Add(m_Readout);

            generateVisualContent += Draw;
            RegisterCallback<GeometryChangedEvent>(_ => Refresh());
            if (!compact)
            {
                RegisterCallback<PointerMoveEvent>(OnPointerMove);
                RegisterCallback<PointerLeaveEvent>(_ => { m_Hover = null; Refresh(); });
                RegisterCallback<PointerDownEvent>(OnPointerDown);
                RegisterCallback<PointerUpEvent>(OnPointerUp);
            }
        }

        /// <summary>Lets the user drag, add and remove points when the curve is a <see cref="PointsResponseCurve"/>.</summary>
        public bool EditPoints { get; set; }

        public IResponseCurve Curve
        {
            get => m_Curve;
            set { m_Curve = value; Refresh(); }
        }

        /// <summary>Names the X axis, e.g. "Speed (m/s)"; <paramref name="unit"/> follows numbers in the readout.</summary>
        public void SetAxis(string label, string unit)
        {
            m_AxisLabel = string.IsNullOrEmpty(label) ? "Value" : label;
            m_Unit = unit;
            Refresh();
        }

        /// <summary>The value a running agent reads right now, drawn as a marker; null hides it.</summary>
        public float? Live
        {
            get => m_Live;
            set
            {
                if (m_Live == value)
                    return;
                m_Live = value;
                Refresh();
            }
        }

        public void Refresh()
        {
            UpdateLabels();
            MarkDirtyRepaint();
        }

        // --- layout ------------------------------------------------------------------------------------------------

        private Rect Plot
        {
            get
            {
                Rect r = contentRect;
                return m_Compact
                    ? new Rect(r.x + 24f, r.y + 6f, Mathf.Max(1f, r.width - 32f), Mathf.Max(1f, r.height - 20f))
                    : new Rect(r.x + 44f, r.y + 22f, Mathf.Max(1f, r.width - 58f), Mathf.Max(1f, r.height - 62f));
            }
        }

        // The X axis covers the curve's range, plus a margin when it has no width.
        private (float min, float max) XRange
        {
            get
            {
                if (m_FrozenX.HasValue)
                    return m_FrozenX.Value;
                if (m_Curve == null)
                    return (0f, 1f);
                float start = m_Curve.Start, end = m_Curve.End;
                return end > start ? (start, end) : (start - 1f, start + 1f);
            }
        }

        // Scores outside 0..1 still show (and are flagged by the graph), so the Y axis stretches to fit them.
        private (float min, float max) YRange
        {
            get
            {
                if (m_FrozenY.HasValue)
                    return m_FrozenY.Value;
                float min = 0f, max = 1f;
                if (m_Curve == null)
                    return (min, max);
                (float x0, float x1) = XRange;
                for (int i = 0; i <= Samples; i++)
                {
                    float y = m_Curve.Evaluate(Mathf.Lerp(x0, x1, i / (float)Samples));
                    if (float.IsFinite(y))
                    {
                        min = Mathf.Min(min, y);
                        max = Mathf.Max(max, y);
                    }
                }
                return (min, max);
            }
        }

        private Vector2 ToPixel(float x, float y, Rect plot, (float min, float max) xr, (float min, float max) yr) =>
            new(Mathf.Lerp(plot.xMin, plot.xMax, Mathf.InverseLerp(xr.min, xr.max, x)),
                Mathf.Lerp(plot.yMax, plot.yMin, Mathf.InverseLerp(yr.min, yr.max, y)));

        private float ToRawX(float pixelX, Rect plot) =>
            Mathf.Lerp(XRange.min, XRange.max, Mathf.InverseLerp(plot.xMin, plot.xMax, pixelX));

        private float ToScore(float pixelY, Rect plot) =>
            Mathf.Lerp(YRange.min, YRange.max, Mathf.InverseLerp(plot.yMax, plot.yMin, pixelY));

        // --- drawing -----------------------------------------------------------------------------------------------

        private void Draw(MeshGenerationContext context)
        {
            Rect plot = Plot;
            if (plot.width < 4f || plot.height < 4f)
                return;
            (float, float) xr = XRange, yr = YRange;
            Painter2D painter = context.painter2D;

            // Grid.
            painter.lineWidth = 1f;
            painter.strokeColor = WithAlpha(Superficial35Palette.Mist, 0.15f);
            foreach (float x in Ticks(xr.Item1, xr.Item2, m_Compact ? 2 : 6))
                Line(painter, ToPixel(x, yr.Item1, plot, xr, yr), ToPixel(x, yr.Item2, plot, xr, yr));
            foreach (float y in ScoreTicks(yr))
                Line(painter, ToPixel(xr.Item1, y, plot, xr, yr), ToPixel(xr.Item2, y, plot, xr, yr));

            // Axes.
            painter.strokeColor = WithAlpha(Superficial35Palette.Mist, 0.6f);
            Line(painter, new Vector2(plot.xMin, plot.yMax), new Vector2(plot.xMax, plot.yMax));
            Line(painter, new Vector2(plot.xMin, plot.yMin), new Vector2(plot.xMin, plot.yMax));
            if (m_Curve == null)
                return;

            // Area under the curve, then the line.
            painter.fillColor = WithAlpha(CurveColor, 0.18f);
            painter.BeginPath();
            painter.MoveTo(ToPixel(xr.Item1, yr.Item1, plot, xr, yr));
            for (int i = 0; i <= Samples; i++)
            {
                float x = Mathf.Lerp(xr.Item1, xr.Item2, i / (float)Samples);
                painter.LineTo(ToPixel(x, m_Curve.Evaluate(x), plot, xr, yr));
            }
            painter.LineTo(ToPixel(xr.Item2, yr.Item1, plot, xr, yr));
            painter.ClosePath();
            painter.Fill();

            painter.lineWidth = m_Compact ? 2f : 2.5f;
            painter.strokeColor = CurveColor;
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            for (int i = 0; i <= Samples; i++)
            {
                float x = Mathf.Lerp(xr.Item1, xr.Item2, i / (float)Samples);
                Vector2 p = ToPixel(x, m_Curve.Evaluate(x), plot, xr, yr);
                if (i == 0)
                    painter.MoveTo(p);
                else
                    painter.LineTo(p);
            }
            painter.Stroke();

            if (EditablePoints is PointsResponseCurve points)
            {
                int selected = SelectedIndex;
                if (selected >= 0)
                {
                    // The selected point's slope handles (none past the curve's ends).
                    Vector2 at = ToPixel(points.Points[selected].time, points.Points[selected].value, plot, xr, yr);
                    (Vector2 inHandle, Vector2 outHandle) = TangentHandles(points, selected, plot);
                    painter.lineWidth = 1.5f;
                    painter.strokeColor = WithAlpha(Superficial35Palette.Gold, 0.8f);
                    if (selected > 0)
                    {
                        Line(painter, at, inHandle);
                        Dot(painter, inHandle, HandleRadius - 1f, Superficial35Palette.Gold);
                    }
                    if (selected < points.Points.length - 1)
                    {
                        Line(painter, at, outHandle);
                        Dot(painter, outHandle, HandleRadius - 1f, Superficial35Palette.Gold);
                    }
                }
                for (int i = 0; i < points.Points.length; i++)
                {
                    Keyframe key = points.Points[i];
                    Dot(painter, ToPixel(key.time, key.value, plot, xr, yr), HandleRadius,
                        i == selected ? Superficial35Palette.Gold : Superficial35Palette.Ice);
                }
            }

            if (m_Live.HasValue)
                Marker(painter, m_Live.Value, plot, xr, yr, Superficial35Palette.Gold);
            if (m_Hover.HasValue)
                Marker(painter, m_Hover.Value, plot, xr, yr, Superficial35Palette.Ice);
        }

        private void Marker(Painter2D painter, float raw, Rect plot, (float, float) xr, (float, float) yr, Color color)
        {
            float x = Mathf.Clamp(raw, xr.Item1, xr.Item2);
            Vector2 p = ToPixel(x, m_Curve.Evaluate(raw), plot, xr, yr);
            painter.lineWidth = 1f;
            painter.strokeColor = WithAlpha(color, 0.6f);
            Line(painter, new Vector2(p.x, plot.yMax), p);
            Dot(painter, p, m_Compact ? 3f : 4f, color);
        }

        private static void Line(Painter2D painter, Vector2 from, Vector2 to)
        {
            painter.BeginPath();
            painter.MoveTo(from);
            painter.LineTo(to);
            painter.Stroke();
        }

        private static void Dot(Painter2D painter, Vector2 at, float radius, Color color)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(at, radius, 0f, 360f);
            painter.Fill();
        }

        private static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        // --- labels ------------------------------------------------------------------------------------------------

        private void UpdateLabels()
        {
            m_LabelsUsed = 0;
            Rect plot = Plot;
            if (plot.width > 4f && plot.height > 4f)
            {
                (float, float) xr = XRange, yr = YRange;
                foreach (float x in Ticks(xr.Item1, xr.Item2, m_Compact ? 2 : 6))
                {
                    Vector2 p = ToPixel(x, yr.Item1, plot, xr, yr);
                    Place(ResponseCurves.Number(x), p.x, p.y + 3f, TextAnchor.UpperCenter, Superficial35Palette.TextMuted);
                }
                foreach (float y in ScoreTicks(yr))
                {
                    Vector2 p = ToPixel(xr.Item1, y, plot, xr, yr);
                    Place(ResponseCurves.Number(y), p.x - 4f, p.y, TextAnchor.MiddleRight, Superficial35Palette.TextMuted);
                }
                if (!m_Compact)
                {
                    Place(m_AxisLabel, plot.center.x, plot.yMax + 20f, TextAnchor.UpperCenter, Superficial35Palette.Text);
                    Place("Score", plot.xMin - 4f, plot.yMin - 18f, TextAnchor.UpperCenter, Superficial35Palette.Text);
                }
            }
            for (int i = 0; i < m_LabelPool.Count; i++)
                m_LabelPool[i].style.display = i < m_LabelsUsed ? DisplayStyle.Flex : DisplayStyle.None;

            m_Readout.text = Readout();
        }

        private string Readout()
        {
            if (m_Curve == null)
                return string.Empty;
            var parts = new List<string>(2);
            if (m_Hover.HasValue)
                parts.Add(Describe(m_Hover.Value));
            if (m_Live.HasValue)
                parts.Add("now " + Describe(m_Live.Value));
            return string.Join("   ", parts);
        }

        private string Describe(float raw)
        {
            string value = ResponseCurves.Number(raw);
            if (!string.IsNullOrEmpty(m_Unit))
                value += " " + m_Unit;
            return $"{value} → {Mathf.Clamp01(m_Curve.Evaluate(raw)).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}";
        }

        private void Place(string text, float x, float y, TextAnchor anchor, Color color)
        {
            if (m_LabelsUsed == m_LabelPool.Count)
            {
                var created = new Label { pickingMode = PickingMode.Ignore };
                created.style.position = Position.Absolute;
                created.style.fontSize = 10f;
                created.style.paddingLeft = created.style.paddingRight = created.style.paddingTop = created.style.paddingBottom = 0f;
                created.style.marginLeft = created.style.marginRight = created.style.marginTop = created.style.marginBottom = 0f;
                m_LabelPool.Add(created);
                m_Labels.Add(created);
            }
            Label label = m_LabelPool[m_LabelsUsed++];
            label.text = text;
            label.style.color = color;
            label.style.left = x;
            label.style.top = y;
            // Shift by a fraction of the label's own size to anchor it.
            float dx = anchor == TextAnchor.UpperCenter ? -50f : anchor == TextAnchor.MiddleRight ? -100f : 0f;
            float dy = anchor == TextAnchor.MiddleRight ? -50f : 0f;
            label.style.translate = new Translate(new Length(dx, LengthUnit.Percent), new Length(dy, LengthUnit.Percent));
        }

        /// <summary>Round-numbered ticks (1, 2 or 5 × a power of ten) across min..max.</summary>
        private static IEnumerable<float> Ticks(float min, float max, int target)
        {
            if (target <= 2)
            {
                yield return min;
                yield return max;
                yield break;
            }
            float span = max - min;
            float rough = span / target;
            float magnitude = Mathf.Pow(10f, Mathf.Floor(Mathf.Log10(rough)));
            float residual = rough / magnitude;
            float step = (residual > 5f ? 10f : residual > 2f ? 5f : residual > 1f ? 2f : 1f) * magnitude;
            for (float x = Mathf.Ceil(min / step - 1e-4f) * step; x <= max + step * 1e-4f; x += step)
                yield return Mathf.Abs(x) < step * 1e-4f ? 0f : x;
        }

        private IEnumerable<float> ScoreTicks((float min, float max) yr)
        {
            if (m_Compact)
            {
                yield return 0f;
                yield return 1f;
                yield break;
            }
            for (float y = 0f; y <= 1.001f; y += 0.25f)
                yield return y;
            if (yr.min < -0.001f)
                yield return yr.min;
            if (yr.max > 1.001f)
                yield return yr.max;
        }

        // --- input -------------------------------------------------------------------------------------------------

        private enum Drag { None, Key, InTangent, OutTangent }

        private PointsResponseCurve EditablePoints => EditPoints ? m_Curve as PointsResponseCurve : null;

        private void OnPointerMove(PointerMoveEvent evt)
        {
            Rect plot = Plot;
            PointsResponseCurve points = EditablePoints;
            if (m_Drag != Drag.None && points != null && m_Selected >= 0 && m_Selected < points.Points.length)
            {
                if (m_Drag == Drag.Key)
                    MoveSelectedKey(points, evt.localPosition, plot);
                else
                    AimSelectedTangent(points, evt.localPosition, plot, m_Drag == Drag.OutTangent);
                PointsChanged?.Invoke();
            }
            m_Hover = plot.Contains(evt.localPosition) ? ToRawX(evt.localPosition.x, plot) : (float?)null;
            Refresh();
        }

        private void MoveSelectedKey(PointsResponseCurve points, Vector2 position, Rect plot)
        {
            Keyframe key = points.Points[m_Selected];
            float x = ToRawX(position.x, plot);
            // Keep points in order: a point can't pass its neighbours.
            if (m_Selected > 0)
                x = Mathf.Max(x, points.Points[m_Selected - 1].time + 1e-3f);
            if (m_Selected < points.Points.length - 1)
                x = Mathf.Min(x, points.Points[m_Selected + 1].time - 1e-3f);
            key.time = x;
            key.value = Mathf.Clamp01(ToScore(position.y, plot));
            m_Selected = points.Points.MoveKey(m_Selected, key);
        }

        // The handle sets the slope; unless the point is Broken, both sides follow so the curve stays smooth.
        private void AimSelectedTangent(PointsResponseCurve points, Vector2 position, Rect plot, bool outSide)
        {
            Vector2 scale = PixelsPerUnit(plot);
            Keyframe key = points.Points[m_Selected];
            Vector2 at = ToPixel(key.time, key.value, plot, XRange, YRange);
            float dx = (position.x - at.x) / scale.x;
            float dy = (at.y - position.y) / scale.y;
            // Each handle stays on its own side of the point.
            dx = outSide ? Mathf.Max(dx, 1e-4f) : Mathf.Min(dx, -1e-4f);
            float slope = Mathf.Clamp(dy / dx, -1e4f, 1e4f);
            bool broken = AnimationUtility.GetKeyBroken(points.Points, m_Selected);
            if (outSide || !broken)
                key.outTangent = slope;
            if (!outSide || !broken)
                key.inTangent = slope;
            points.Points.MoveKey(m_Selected, key);
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            PointsResponseCurve points = EditablePoints;
            if (points == null)
            {
                if (EditPoints && evt.button == 0 && evt.clickCount == 2 && m_Curve != null)
                {
                    DoubleClickedShape?.Invoke();
                    evt.StopPropagation();
                }
                return;
            }
            Rect plot = Plot;
            Vector2 position = evt.localPosition;

            if (evt.button == 0 && m_Selected >= 0 && m_Selected < points.Points.length)
            {
                (Vector2 inHandle, Vector2 outHandle) = TangentHandles(points, m_Selected, plot);
                Drag tangent = Vector2.Distance(position, outHandle) <= HandleRadius + 3f && m_Selected < points.Points.length - 1 ? Drag.OutTangent
                    : Vector2.Distance(position, inHandle) <= HandleRadius + 3f && m_Selected > 0 ? Drag.InTangent
                    : Drag.None;
                if (tangent != Drag.None)
                {
                    BeginDrag(tangent, evt.pointerId);
                    evt.StopPropagation();
                    return;
                }
            }

            int hit = HitPoint(points, position, plot);
            if (evt.button == 1)
            {
                ShowMenu(points, hit, position, plot);
                evt.StopPropagation();
            }
            else if (evt.button == 0 && hit >= 0)
            {
                Select(hit);
                BeginDrag(Drag.Key, evt.pointerId);
                evt.StopPropagation();
            }
            else if (evt.button == 0 && evt.clickCount == 2 && plot.Contains(position))
            {
                AddPoint(points, position, plot);
                evt.StopPropagation();
            }
            else if (evt.button == 0)
            {
                Select(-1);
            }
            Refresh();
        }

        private void BeginDrag(Drag drag, int pointerId)
        {
            m_Drag = drag;
            m_FrozenX = XRange;
            m_FrozenY = YRange;
            this.CapturePointer(pointerId);
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (m_Drag == Drag.None)
                return;
            m_Drag = Drag.None;
            m_FrozenX = m_FrozenY = null;
            this.ReleasePointer(evt.pointerId);
            Refresh();
        }

        private void AddPoint(PointsResponseCurve points, Vector2 position, Rect plot)
        {
            int added = points.Points.AddKey(new Keyframe(ToRawX(position.x, plot), Mathf.Clamp01(ToScore(position.y, plot))));
            if (added < 0)
                return;
            points.Points.SmoothTangents(added, 0f);
            Select(added);
            PointsChanged?.Invoke();
        }

        // Right-click menu, like the Animation window's: remove a point or set how its curve bends through it.
        private void ShowMenu(PointsResponseCurve points, int hit, Vector2 position, Rect plot)
        {
            var menu = new GenericMenu();
            if (hit < 0)
            {
                if (plot.Contains(position))
                    menu.AddItem(new GUIContent("Add Point"), false, () => AddPoint(points, position, plot));
                menu.ShowAsContext();
                return;
            }
            Select(hit);
            AnimationCurve curve = points.Points;
            bool broken = AnimationUtility.GetKeyBroken(curve, hit);
            void Apply(Action change)
            {
                change();
                PointsChanged?.Invoke();
                Refresh();
            }
            menu.AddItem(new GUIContent("Smooth"), false, () => Apply(() => { AnimationUtility.SetKeyBroken(curve, hit, false); curve.SmoothTangents(hit, 0f); }));
            menu.AddItem(new GUIContent("Flat"), false, () => Apply(() => SetTangents(curve, hit, 0f, 0f)));
            menu.AddItem(new GUIContent("Linear"), false, () => Apply(() => SetTangents(curve, hit, LinearSlope(curve, hit, -1), LinearSlope(curve, hit, 1))));
            menu.AddItem(new GUIContent("Broken"), broken, () => Apply(() => AnimationUtility.SetKeyBroken(curve, hit, !broken)));
            menu.AddSeparator(string.Empty);
            if (curve.length > 2)
                menu.AddItem(new GUIContent("Delete Point"), false, () => Apply(() => { curve.RemoveKey(hit); Select(-1); }));
            else
                menu.AddDisabledItem(new GUIContent("Delete Point (a curve needs two)"));
            menu.ShowAsContext();
        }

        /// <summary>Sets both slopes of a point; different slopes mark it Broken.</summary>
        public static void SetTangents(AnimationCurve curve, int index, float inSlope, float outSlope)
        {
            Keyframe key = curve[index];
            key.inTangent = inSlope;
            key.outTangent = outSlope;
            curve.MoveKey(index, key);
            AnimationUtility.SetKeyBroken(curve, index, !Mathf.Approximately(inSlope, outSlope));
        }

        // Slope of the straight line to the neighbour on one side (0 at the ends).
        private static float LinearSlope(AnimationCurve curve, int index, int side)
        {
            int other = index + side;
            if (other < 0 || other >= curve.length)
                return 0f;
            Keyframe a = curve[index], b = curve[other];
            return Mathf.Abs(b.time - a.time) < 1e-6f ? 0f : (b.value - a.value) / (b.time - a.time);
        }

        private void Select(int index)
        {
            if (m_Selected == index)
                return;
            m_Selected = index;
            SelectionChanged?.Invoke();
        }

        private Vector2 PixelsPerUnit(Rect plot)
        {
            (float x0, float x1) = XRange;
            (float y0, float y1) = YRange;
            return new Vector2(plot.width / Mathf.Max(1e-6f, x1 - x0), plot.height / Mathf.Max(1e-6f, y1 - y0));
        }

        // Handles sit a fixed distance from the point along each slope.
        private (Vector2 inHandle, Vector2 outHandle) TangentHandles(PointsResponseCurve points, int index, Rect plot)
        {
            Keyframe key = points.Points[index];
            Vector2 at = ToPixel(key.time, key.value, plot, XRange, YRange);
            Vector2 scale = PixelsPerUnit(plot);
            Vector2 Direction(float slope) => new Vector2(scale.x, -slope * scale.y).normalized * TangentLength;
            return (at - Direction(key.inTangent), at + Direction(key.outTangent));
        }

        private int HitPoint(PointsResponseCurve points, Vector2 position, Rect plot)
        {
            (float, float) xr = XRange, yr = YRange;
            for (int i = 0; i < points.Points.length; i++)
            {
                Keyframe key = points.Points[i];
                if (Vector2.Distance(ToPixel(key.time, key.value, plot, xr, yr), position) <= HandleRadius + 3f)
                    return i;
            }
            return -1;
        }
    }
}
