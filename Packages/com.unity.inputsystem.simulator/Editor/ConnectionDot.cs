using UnityEngine.UIElements;

namespace Unity.GamepadSimulator.Editor
{
    public class ConnectionDot : VisualElement
    {
        public ConnectionDot()
        {
            AddToClassList("sim-dot");
            pickingMode = PickingMode.Ignore;
        }

        public void SetConnected(bool connected)
        {
            EnableInClassList("sim-dot--connected", connected);
            EnableInClassList("sim-dot--disconnected", !connected);
        }
    }
}
