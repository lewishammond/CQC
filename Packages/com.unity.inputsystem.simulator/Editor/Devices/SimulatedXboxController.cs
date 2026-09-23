using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.XInput;

namespace Unity.GamepadSimulator.Editor
{
    [InputControlLayout(displayName = "Simulated Xbox Controller")]
#if UNITY_EDITOR_WIN
    public class SimulatedXboxController : XInputControllerWindows, ISimulatedDevice
#else
    public class SimulatedXboxController : XInputController, ISimulatedDevice
#endif
    {
    }
}
