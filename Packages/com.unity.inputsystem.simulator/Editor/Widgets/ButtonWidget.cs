using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public class ButtonWidget : WidgetElement
    {
        public ButtonWidget(WidgetDefinition definition, SimulatedController controller)
            : base(definition, controller)
        {
            tooltip = $"{definition.path}\nHold to press. Right-click to latch.";
            if (!string.IsNullOrEmpty(definition.label))
                AddLabel(definition.label);
            if (definition.glyph != WidgetGlyph.None)
                generateVisualContent += DrawGlyph;

            m_Latched = pressed;
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => Release());
            Refresh();
        }

        bool pressed => m_Controller.GetValue(m_Definition.path).x > 0.5f;

        public override void Refresh() => SetHighlight(this, pressed, m_Definition.color);

        void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button == LeftButton)
            {
                this.CapturePointer(evt.pointerId);
                m_Controller.SetValue(m_Definition.path, 1f);
            }
            else if (evt.button == RightButton)
            {
                m_Latched = !m_Latched;
                m_Controller.SetValue(m_Definition.path, m_Latched ? 1f : 0f);
            }
            Refresh();
            evt.StopPropagation();
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.button != LeftButton)
                return;

            this.ReleasePointer(evt.pointerId);
            Release();
            evt.StopPropagation();
        }

        void Release()
        {
            if (!m_Latched && pressed)
                m_Controller.SetValue(m_Definition.path, 0f);
            Refresh();
        }

        void DrawGlyph(MeshGenerationContext context) =>
            GlyphPainter.Draw(context.painter2D, m_Definition.glyph, contentRect, m_Definition.labelColor);
    }
}
