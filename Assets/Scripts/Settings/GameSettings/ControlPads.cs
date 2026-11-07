using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Settings
{
    /// <summary>
    /// Links input devices to <see cref="ControlProfiles"/>: the key a device's controls are saved under, and applying a
    /// profile's dead zones and bindings to an actions asset.
    /// </summary>
    public static class ControlPads
    {
        public const string KeyboardScheme = "Keyboard&Mouse";
        public const string GamepadScheme = "Gamepad";

        /// <summary>
        /// The key a device's own controls are saved under. Keyboard and mouse share one key. A pad uses its layout plus
        /// its serial number, or its slot among pads of the same layout when it has none.
        /// </summary>
        public static string KeyFor(InputDevice device)
        {
            if (device == null)
                return null;
            if (device is Keyboard || device is Mouse || device is Pointer)
                return KeyboardScheme;
            string serial = device.description.serial;
            if (!string.IsNullOrEmpty(serial))
                return device.layout + ":" + serial;
            int slot = 0;
            foreach (var other in InputSystem.devices) {
                if (other == device)
                    break;
                if (other.layout == device.layout)
                    slot++;
            }
            return device.layout + "#" + slot;
        }

        /// <summary>The first gamepad among <paramref name="devices"/> (its key wins over the keyboard's), else the first device.</summary>
        public static InputDevice Primary(System.Collections.Generic.IReadOnlyList<InputDevice> devices)
        {
            if (devices == null || devices.Count == 0)
                return null;
            foreach (var device in devices)
                if (device is Gamepad || device is Joystick)
                    return device;
            return devices[0];
        }

        /// <summary>Puts <paramref name="controls"/>' bindings on <paramref name="actions"/> (both schemes' overrides).</summary>
        public static void ApplyBindings(InputActionAsset actions, PlayerControlSettings controls)
        {
            if (actions == null || controls == null)
                return;
            actions.RemoveAllBindingOverrides();
            Load(actions, controls.KeyboardBindings);
            Load(actions, controls.GamepadBindings);
        }

        /// <summary>True when <paramref name="binding"/> is used by <paramref name="scheme"/> (composite parts included).</summary>
        public static bool InScheme(InputBinding binding, string scheme) =>
            !string.IsNullOrEmpty(binding.groups) && binding.groups.Contains(scheme);

        /// <summary>Removes values inside <paramref name="deadZone"/> and rescales the rest to 0-1 (radial).</summary>
        public static Vector2 ApplyDeadZone(Vector2 stick, float deadZone)
        {
            float magnitude = stick.magnitude;
            deadZone = Mathf.Clamp(deadZone, 0f, 0.95f);
            if (magnitude <= deadZone)
                return Vector2.zero;
            return stick / magnitude * Mathf.Min(1f, (magnitude - deadZone) / (1f - deadZone));
        }

        private static void Load(InputActionAsset actions, string json)
        {
            if (string.IsNullOrEmpty(json))
                return;
            try {
                actions.LoadBindingOverridesFromJson(json, removeExisting: false);
            } catch (System.Exception e) {
                Debug.LogWarning("Ignoring damaged saved bindings: " + e.Message);
            }
        }
    }
}
