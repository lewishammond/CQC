using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs
{
    public static class PlayerInputGlyphResolver
    {
        public static bool TryGetSpriteTag(PlayerInput playerInput, InputGlyphCatalog catalog, InputActionReference actionReference, out string spriteTag)
        {
            spriteTag = null;

            if (playerInput == null || playerInput.actions == null || catalog == null || actionReference == null || actionReference.action == null)
            {
                return false;
            }

            InputAction action = playerInput.actions.FindAction(actionReference.action.id);
            if (action == null)
            {
                return false;
            }

            InputDevice device = GetActiveDevice(playerInput);
            InputControl control = GetControlForDevice(action, device);
            if (control == null)
            {
                return false;
            }

            bool isPlatformGlyphSetRequired = catalog.TryGetRequiredGlyphSet(out InputGlyphSet requiredGlyphSet);
            InputGlyphSet glyphSet = isPlatformGlyphSetRequired ? requiredGlyphSet : GetGlyphSet(playerInput, device);
            string controlPath = isPlatformGlyphSetRequired
                ? GetControlPathForGlyphSet(action, glyphSet, control.path)
                : control.path;

            if (catalog.TryGetSpriteTag(glyphSet, controlPath, out spriteTag))
            {
                return true;
            }

            return glyphSet != InputGlyphSet.GenericGamepad &&
                   catalog.TryGetSpriteTag(InputGlyphSet.GenericGamepad, control.path, out spriteTag);
        }

        private static InputDevice GetActiveDevice(PlayerInput playerInput)
        {
            foreach (InputDevice device in playerInput.user.pairedDevices)
            {
                if (MatchesCurrentControlScheme(playerInput, device))
                {
                    return device;
                }
            }

            return playerInput.user.pairedDevices.Count > 0 ? playerInput.user.pairedDevices[0] : null;
        }

        public static InputGlyphSet GetGlyphSet(PlayerInput playerInput)
        {
            return GetGlyphSet(playerInput, GetActiveDevice(playerInput));
        }

        private static bool MatchesCurrentControlScheme(PlayerInput playerInput, InputDevice device)
        {
            string controlScheme = playerInput.currentControlScheme;
            return controlScheme switch
            {
                "Keyboard&Mouse" => device is Keyboard || device is Mouse,
                "Gamepad" => device is Gamepad,
                "Joystick" => device is Joystick,
                "Touch" => device is Touchscreen,
                "XR" => device.layout.Contains("XR", StringComparison.OrdinalIgnoreCase),
                _ => false
            };
        }

        private static InputControl GetControlForDevice(InputAction action, InputDevice device)
        {
            if (device == null)
            {
                return null;
            }

            foreach (InputControl control in action.controls)
            {
                if (control.device == device)
                {
                    return control;
                }
            }

            return null;
        }

        private static string GetControlPathForGlyphSet(InputAction action, InputGlyphSet glyphSet, string fallbackControlPath)
        {
            if (glyphSet is not (InputGlyphSet.Xbox or InputGlyphSet.PlayStation or InputGlyphSet.Switch or InputGlyphSet.GenericGamepad))
            {
                return fallbackControlPath;
            }

            foreach (InputBinding binding in action.bindings)
            {
                if (!binding.isComposite && !binding.isPartOfComposite &&
                    binding.effectivePath?.Contains("<Gamepad>", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return binding.effectivePath;
                }
            }

            foreach (InputBinding binding in action.bindings)
            {
                if (binding.effectivePath?.Contains("{Submit}", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "<Gamepad>/buttonSouth";
                }

                if (binding.effectivePath?.Contains("{Cancel}", StringComparison.OrdinalIgnoreCase) == true)
                {
                    return "<Gamepad>/buttonEast";
                }
            }

            return fallbackControlPath;
        }

        private static InputGlyphSet GetGlyphSet(PlayerInput playerInput, InputDevice device)
        {
            if (playerInput.currentControlScheme == "Keyboard&Mouse")
            {
                return InputGlyphSet.KeyboardMouse;
            }

            if (device is not Gamepad)
            {
                return InputGlyphSet.GenericGamepad;
            }

            string deviceName = $"{device.layout} {device.description.product} {device.description.manufacturer}".ToLowerInvariant();
            if (deviceName.Contains("dualshock") || deviceName.Contains("dualsense") || deviceName.Contains("playstation"))
            {
                return InputGlyphSet.PlayStation;
            }

            if (deviceName.Contains("switch") || deviceName.Contains("nintendo"))
            {
                return InputGlyphSet.Switch;
            }

            return InputGlyphSet.Xbox;
        }
    }
}
