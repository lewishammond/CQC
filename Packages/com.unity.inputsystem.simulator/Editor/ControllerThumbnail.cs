using System;
using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public class ControllerThumbnail : VisualElement
    {
        readonly SimulatedController m_Controller;
        readonly ControllerBodyElement m_Body;
        readonly Label m_Status;
        readonly ConnectionDot m_Dot;

        public ControllerThumbnail(SimulatedController controller, Action<int> onSelect)
        {
            m_Controller = controller;
            AddToClassList("sim-thumbnail");

            var header = new VisualElement { pickingMode = PickingMode.Ignore };
            header.AddToClassList("sim-thumbnail-header");
            m_Dot = new ConnectionDot();
            header.Add(m_Dot);
            header.Add(new Label($"Controller {controller.index + 1}") { pickingMode = PickingMode.Ignore });
            Add(header);

            m_Body = new ControllerBodyElement(true);
            m_Body.AddToClassList("sim-thumbnail-body");
            Add(m_Body);

            m_Status = new Label { pickingMode = PickingMode.Ignore };
            m_Status.AddToClassList("sim-thumbnail-status");
            Add(m_Status);

            RegisterCallback<PointerDownEvent>(_ => onSelect(controller.index));
        }

        public void Refresh(bool selected)
        {
            var connected = m_Controller.device != null;
            EnableInClassList("sim-thumbnail--selected", selected);
            EnableInClassList("sim-thumbnail--disconnected", !connected);
            m_Dot.SetConnected(connected);
            m_Body.SetProfile(ControllerProfile.Get(m_Controller.type), ControllerProfile.GetSlotColor(m_Controller.index));
            m_Status.text = connected ? m_Controller.type.GetShortName() : "Disconnected";
        }
    }
}
