using System;

namespace Unity.GamepadSimulator.Editor
{
    public enum ControllerType
    {
        DualSense,
        Xbox,
        SwitchPro
    }

    public static class ControllerTypeExtensions
    {
        public static Type GetDeviceType(this ControllerType type)
        {
            switch (type)
            {
                case ControllerType.DualSense:
                    return typeof(SimulatedDualSenseGamepad);
                case ControllerType.Xbox:
                    return typeof(SimulatedXboxController);
                case ControllerType.SwitchPro:
                    return typeof(SimulatedSwitchProController);
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
        }

        public static string GetShortName(this ControllerType type)
        {
            switch (type)
            {
                case ControllerType.DualSense:
                    return "DualSense";
                case ControllerType.Xbox:
                    return "Xbox";
                case ControllerType.SwitchPro:
                    return "Switch Pro";
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
        }

        public static string GetDisplayName(this ControllerType type)
        {
            switch (type)
            {
                case ControllerType.DualSense:
                    return "PlayStation DualSense";
                case ControllerType.Xbox:
                    return "Xbox Controller";
                case ControllerType.SwitchPro:
                    return "Switch Pro Controller";
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
        }
    }
}
