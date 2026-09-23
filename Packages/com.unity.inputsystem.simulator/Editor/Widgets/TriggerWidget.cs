using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public class TriggerWidget : WidgetElement
    {
        static readonly Color k_Fill = new Color(1f, 0.55f, 0.1f, 0.8f);

        readonly VisualElement m_Fill;

        public TriggerWidget(WidgetDefinition definition, SimulatedController controller)
            : base(definition, controller)
        {
            tooltip = $"{definition.path}\nDrag down to pull. Right-click to latch at full.";
            AddToClassList("sim-trigger");

            m_Fill = new VisualElement { pickingMode = PickingMode.Ignore };
            m_Fill.AddToClassList("sim-trigger-fill");
            m_Fill.style.backgroundColor = k_Fill;
            Add(m_Fill);
            AddLabel(definition.label);

            m_Latched = value >= 1f;
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => Release());
            Refresh();
        }

        float value => m_Controller.GetValue(m_Definition.path).x;

        public override void Refresh()
        {
            m_Fill.style.height = Length.Percent(value * 100f);
            SetHighlight(this, false, m_Definition.color);
        }

        void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button == LeftButton)
            {
                this.CapturePointer(evt.pointerId);
                Pull(evt.localPosition.y);
            }
            else if (evt.button == RightButton)
            {
                m_Latched = !m_Latched;
                m_Controller.SetValue(m_Definition.path, m_Latched ? 1f : 0f);
                Refresh();
            }
            evt.StopPropagation();
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (this.HasPointerCapture(evt.pointerId))
                Pull(evt.localPosition.y);
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.button != LeftButton)
                return;

            this.ReleasePointer(evt.pointerId);
            Release();
            evt.StopPropagation();
        }

        void Pull(float localY)
        {
            m_Controller.SetValue(m_Definition.path, Mathf.Clamp01(localY / contentRect.height));
            Refresh();
        }

        void Release()
        {
            if (!m_Latched && value > 0f)
                m_Controller.SetValue(m_Definition.path, 0f);
            Refresh();
        }
    }
}
