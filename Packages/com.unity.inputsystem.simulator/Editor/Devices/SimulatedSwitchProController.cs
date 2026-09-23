using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.Switch;

namespace Unity.GamepadSimulator.Editor
{
    [InputControlLayout(displayName = "Simulated Switch Pro Controller")]
    public class SimulatedSwitchProController : SwitchProControllerHID, ISimulatedDevice
    {
    }
}
