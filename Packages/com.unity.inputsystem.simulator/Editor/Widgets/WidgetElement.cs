using UnityEngine;
using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public abstract class WidgetElement : VisualElement
    {
        protected const int LeftButton = 0;
        protected const int RightButton = 1;

        static readonly Color k_Highlight = new Color(1f, 0.55f, 0.1f);

        protected readonly WidgetDefinition m_Definition;
        protected readonly SimulatedController m_Controller;
        protected bool m_Latched;

        protected WidgetElement(WidgetDefinition definition, SimulatedController controller)
        {
            m_Definition = definition;
            m_Controller = controller;

            AddToClassList("sim-widget");
            AddToClassList("sim-shape-" + definition.shape.ToString().ToLowerInvariant());
            style.position = Position.Absolute;
            style.left = Length.Percent((definition.center.x - definition.size.x * 0.5f) * 100f);
            style.top = Length.Percent((definition.center.y - definition.size.y * 0.5f * ControllerProfile.Aspect) * 100f);
            style.width = Length.Percent(definition.size.x * 100f);
            style.height = Length.Percent(definition.size.y * ControllerProfile.Aspect * 100f);
            style.backgroundColor = definition.color;
            tooltip = definition.path;
        }

        public abstract void Refresh();

        protected void SetHighlight(VisualElement target, bool active, Color baseColor)
        {
            target.style.backgroundColor = active ? Color.Lerp(baseColor, k_Highlight, 0.65f) : baseColor;
            var border = m_Latched ? k_Highlight : Color.Lerp(baseColor, Color.black, 0.3f);
            target.style.borderTopColor = border;
            target.style.borderBottomColor = border;
            target.style.borderLeftColor = border;
            target.style.borderRightColor = border;
        }

        protected Label AddLabel(string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("sim-widget-label");
            label.style.color = m_Definition.labelColor;
            Add(label);
            return label;
        }
    }
}
