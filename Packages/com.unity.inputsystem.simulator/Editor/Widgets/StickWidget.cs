using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public class StickWidget : WidgetElement
    {
        const float k_KnobFraction = 0.66f;

        readonly VisualElement m_Knob;
        readonly Color m_KnobColor;

        public StickWidget(WidgetDefinition definition, SimulatedController controller)
            : base(definition, controller)
        {
            tooltip = $"{definition.path}\nDrag to move. Right-click to latch {definition.pressPath}.";
            AddToClassList("sim-stick");
            style.backgroundColor = Color.Lerp(definition.color, Color.black, 0.15f);

            m_KnobColor = Color.Lerp(definition.color, Color.white, 0.2f);
            m_Knob = new VisualElement { pickingMode = PickingMode.Ignore };
            m_Knob.AddToClassList("sim-stick-knob");
            m_Knob.style.width = Length.Percent(k_KnobFraction * 100f);
            m_Knob.style.height = Length.Percent(k_KnobFraction * 100f);
            Add(m_Knob);

            m_Latched = m_Controller.GetValue(definition.pressPath).x > 0.5f;
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => Recenter());
            Refresh();
        }

        public override void Refresh()
        {
            var value = m_Controller.GetValue(m_Definition.path);
            var travel = (1f - k_KnobFraction) * 0.5f * 100f;
            m_Knob.style.left = Length.Percent(travel + value.x * travel);
            m_Knob.style.top = Length.Percent(travel - value.y * travel);
            SetHighlight(m_Knob, m_Latched, m_KnobColor);
        }

        void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button == LeftButton)
            {
                this.CapturePointer(evt.pointerId);
                Move(evt.localPosition);
            }
            else if (evt.button == RightButton)
            {
                m_Latched = !m_Latched;
                m_Controller.SetValue(m_Definition.pressPath, m_Latched ? 1f : 0f);
                Refresh();
            }
            evt.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (this.HasPointerCapture(evt.pointerId))
                Move(evt.localPosition);
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.button != LeftButton)
                return;

            this.ReleasePointer(evt.pointerId);
            Recenter();
            evt.StopPropagation();
        }

        void Move(Vector2 localPosition)
        {
            var rect = contentRect;
            var offset = (localPosition - rect.center) / (rect.width * 0.5f);
            var value = Vector2.ClampMagnitude(new Vector2(offset.x, -offset.y), 1f);
            m_Controller.SetValue(m_Definition.path, value);
            Refresh();
        }

        void Recenter()
        {
            if (m_Controller.GetValue(m_Definition.path) != Vector2.zero)
                m_Controller.SetValue(m_Definition.path, Vector2.zero);
            Refresh();
        }
    }
}
