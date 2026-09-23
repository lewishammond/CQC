using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public class ControllerBodyElement : VisualElement
    {
        ControllerProfile m_Profile;
        Color m_SlotColor;
        bool m_DrawWidgets;
        Vector2 m_Scale;

        public ControllerBodyElement(bool drawWidgets)
        {
            m_DrawWidgets = drawWidgets;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += OnGenerateVisualContent;
        }

        public void SetProfile(ControllerProfile profile, Color slotColor)
        {
            m_Profile = profile;
            m_SlotColor = slotColor;
            MarkDirtyRepaint();
        }

        Vector2 P(float x, float y) => new Vector2(x * m_Scale.x, y * m_Scale.y);

        void OnGenerateVisualContent(MeshGenerationContext context)
        {
            if (m_Profile == null)
                return;

            m_Scale = contentRect.size;
            var painter = context.painter2D;

            painter.lineJoin = LineJoin.Round;
            painter.fillColor = new Color(0f, 0f, 0f, 0.3f);
            ShellPath(painter, new Vector2(0f, 0.02f));
            painter.Fill();

            painter.fillColor = m_Profile.bodyColor;
            painter.strokeColor = m_Profile.outlineColor;
            painter.lineWidth = Mathf.Max(1f, m_Scale.x * 0.004f);
            ShellPath(painter, Vector2.zero);
            painter.Fill();
            painter.Stroke();

            if (m_Profile.type == ControllerType.DualSense)
                DrawDualSenseDetails(painter);
            else if (m_Profile.type == ControllerType.Xbox)
                DrawXboxGuide(painter);

            if (m_Profile.dpadPlate)
                DrawDpadPlate(painter);

            if (m_DrawWidgets)
                DrawWidgetMarkers(painter);
        }

        void ShellPath(Painter2D painter, Vector2 offset)
        {
            Vector2 Q(float x, float y) => P(x + offset.x, y + offset.y);

            painter.BeginPath();
            painter.MoveTo(Q(0.30f, 0.22f));
            painter.LineTo(Q(0.70f, 0.22f));
            painter.BezierCurveTo(Q(0.80f, 0.22f), Q(0.86f, 0.24f), Q(0.88f, 0.28f));
            painter.BezierCurveTo(Q(0.93f, 0.40f), Q(0.98f, 0.80f), Q(0.93f, 0.88f));
            painter.BezierCurveTo(Q(0.89f, 0.97f), Q(0.83f, 0.97f), Q(0.80f, 0.92f));
            painter.BezierCurveTo(Q(0.76f, 0.86f), Q(0.72f, 0.74f), Q(0.66f, 0.72f));
            painter.LineTo(Q(0.34f, 0.72f));
            painter.BezierCurveTo(Q(0.28f, 0.74f), Q(0.24f, 0.86f), Q(0.20f, 0.92f));
            painter.BezierCurveTo(Q(0.17f, 0.97f), Q(0.11f, 0.97f), Q(0.07f, 0.88f));
            painter.BezierCurveTo(Q(0.02f, 0.80f), Q(0.07f, 0.40f), Q(0.12f, 0.28f));
            painter.BezierCurveTo(Q(0.14f, 0.24f), Q(0.20f, 0.22f), Q(0.30f, 0.22f));
            painter.ClosePath();
        }

        void DrawXboxGuide(Painter2D painter)
        {
            painter.lineWidth = Mathf.Max(1.5f, m_Scale.x * 0.005f);
            DrawCircle(painter, P(0.5f, 0.3f), 0.026f * m_Scale.x, m_Profile.bodyAccentColor, m_SlotColor);
        }

        void DrawDpadPlate(Painter2D painter)
        {
            var c = m_Profile.dpadCenter;
            var arm = 0.069f;
            var half = 0.0245f;
            var a = ControllerProfile.Aspect;
            painter.fillColor = m_Profile.bodyAccentColor;
            painter.BeginPath();
            painter.MoveTo(P(c.x - half, c.y - arm * a));
            painter.LineTo(P(c.x + half, c.y - arm * a));
            painter.LineTo(P(c.x + half, c.y - half * a));
            painter.LineTo(P(c.x + arm, c.y - half * a));
            painter.LineTo(P(c.x + arm, c.y + half * a));
            painter.LineTo(P(c.x + half, c.y + half * a));
            painter.LineTo(P(c.x + half, c.y + arm * a));
            painter.LineTo(P(c.x - half, c.y + arm * a));
            painter.LineTo(P(c.x - half, c.y + half * a));
            painter.LineTo(P(c.x - arm, c.y + half * a));
            painter.LineTo(P(c.x - arm, c.y - half * a));
            painter.LineTo(P(c.x - half, c.y - half * a));
            painter.ClosePath();
            painter.Fill();
        }

        void DrawDualSenseDetails(Painter2D painter)
        {
            painter.fillColor = m_Profile.bodyAccentColor;
            painter.BeginPath();
            painter.MoveTo(P(0.31f, 0.46f));
            painter.LineTo(P(0.69f, 0.46f));
            painter.BezierCurveTo(P(0.70f, 0.60f), P(0.68f, 0.70f), P(0.66f, 0.72f));
            painter.LineTo(P(0.34f, 0.72f));
            painter.BezierCurveTo(P(0.32f, 0.70f), P(0.30f, 0.60f), P(0.31f, 0.46f));
            painter.ClosePath();
            painter.Fill();

            var padHalf = new Vector2(0.14f, 0.083f * ControllerProfile.Aspect);
            var center = new Vector2(0.5f, 0.35f);
            painter.fillColor = m_SlotColor;
            painter.BeginPath();
            painter.MoveTo(P(center.x - padHalf.x, center.y - padHalf.y));
            painter.LineTo(P(center.x + padHalf.x, center.y - padHalf.y));
            painter.LineTo(P(center.x + padHalf.x - 0.01f, center.y + padHalf.y));
            painter.LineTo(P(center.x - padHalf.x + 0.01f, center.y + padHalf.y));
            painter.ClosePath();
            painter.Fill();
        }

        void DrawWidgetMarkers(Painter2D painter)
        {
            foreach (var widget in m_Profile.widgets)
            {
                var center = P(widget.center.x, widget.center.y);
                var radius = Mathf.Min(widget.size.x, widget.size.y) * 0.5f * m_Scale.x;
                if (widget.shape == WidgetShape.Circle)
                {
                    DrawCircle(painter, center, radius, widget.color, m_Profile.outlineColor);
                    continue;
                }

                var half = new Vector2(widget.size.x * 0.5f * m_Scale.x, widget.size.y * 0.5f * m_Scale.x);
                painter.fillColor = widget.color;
                painter.BeginPath();
                painter.MoveTo(center + new Vector2(-half.x, -half.y));
                painter.LineTo(center + new Vector2(half.x, -half.y));
                painter.LineTo(center + new Vector2(half.x, half.y));
                painter.LineTo(center + new Vector2(-half.x, half.y));
                painter.ClosePath();
                painter.Fill();
            }
        }

        static void DrawCircle(Painter2D painter, Vector2 center, float radius, Color fill, Color stroke)
        {
            painter.fillColor = fill;
            painter.strokeColor = stroke;
            painter.BeginPath();
            painter.Arc(center, radius, 0f, 360f);
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }
    }
}
