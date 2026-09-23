using UnityEditor;
using UnityEngine.InputSystem;

namespace Unity.GamepadSimulator.Editor
{
    [InitializeOnLoad]
    public static class SimulatedLayouts
    {
        static SimulatedLayouts()
        {
            Register();
            InputSystem.onDeviceChange += OnDeviceChange;
            EditorApplication.delayCall += () => SimulatorState.instance.RestoreDevices();
        }

        public static void Register()
        {
            InputSystem.RegisterLayout<SimulatedDualSenseGamepad>();
            InputSystem.RegisterLayout<SimulatedXboxController>();
            InputSystem.RegisterLayout<SimulatedSwitchProController>();
        }

        static void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Removed && device is ISimulatedDevice)
                SimulatorState.instance.OnDeviceRemoved(device);
        }
    }
}
