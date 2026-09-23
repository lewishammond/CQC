using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Layouts;

namespace Unity.GamepadSimulator.Editor
{
    [InputControlLayout(displayName = "Simulated DualSense")]
    public class SimulatedDualSenseGamepad : DualSenseGamepadHID, ISimulatedDevice
    {
    }
}
