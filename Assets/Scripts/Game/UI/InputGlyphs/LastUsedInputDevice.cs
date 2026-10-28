using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CQC.Game.UI.InputGlyphs
{
    /// <summary>
    /// The glyph set of the device that last drove any input action, in any asset (menus, per-player clones, ships).
    /// Shared-screen prompts show this so a keyboard/controller switch updates them everywhere.
    /// </summary>
    /// <remarks>Pointer movement alone doesn't count, so a nudged mouse doesn't flip prompts away from a controller.</remarks>
    [AutoStaticsCleanup]
    public static partial class LastUsedInputDevice
    {
        private static InputGlyphSet s_Current = InputGlyphSet.None;
        private static bool s_Listening;
        private static Action s_Changed;

        /// <summary>Raised when <see cref="Current"/> changes.</summary>
        public static event Action Changed
        {
            add
            {
                EnsureListening();
                s_Changed += value;
            }
            remove => s_Changed -= value;
        }

        /// <summary>The last-used glyph set; the most recently updated device until an action fires.</summary>
        public static InputGlyphSet Current
        {
            get
            {
                EnsureListening();
                if (s_Current == InputGlyphSet.None)
                    s_Current = GetMostRecentGlyphSet();
                return s_Current != InputGlyphSet.None ? s_Current : InputGlyphSet.KeyboardMouse;
            }
        }

        /// <summary>Records <paramref name="device"/> as the last used one.</summary>
        public static void Report(InputDevice device)
        {
            if (device is not (Keyboard or Mouse or Gamepad))
                return;

            InputGlyphSet set = PlayerInputGlyphResolver.GetGlyphSet(device);
            if (set == s_Current)
                return;

            s_Current = set;
            s_Changed?.Invoke();
        }

        // Tests swap the Input System's state out from under the subscription, so they re-subscribe on a clean slate.
        internal static void ResetForTests(bool listen)
        {
            InputSystem.onActionChange -= OnActionChange;
            s_Listening = false;
            s_Current = InputGlyphSet.None;
            s_Changed = null;
            if (listen)
                EnsureListening();
        }

        // Listens from startup, so presses before any prompt is shown still count.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void StartListening() => EnsureListening();

        private static void EnsureListening()
        {
            if (s_Listening)
                return;
            s_Listening = true;
            // Removed first: statics are reset between Play Mode sessions but the Input System's callback list isn't.
            InputSystem.onActionChange -= OnActionChange;
            InputSystem.onActionChange += OnActionChange;
        }

        private static void OnActionChange(object obj, InputActionChange change)
        {
            if (change != InputActionChange.ActionPerformed || obj is not InputAction action)
                return;

            InputControl control = action.activeControl;
            if (control == null || IsPointerMotion(control))
                return;

            Report(control.device);
        }

        // Position/delta (or one of their axes); scroll and buttons still count.
        private static bool IsPointerMotion(InputControl control)
        {
            if (control.device is not Pointer pointer)
                return false;
            InputControl stick = control is Vector2Control ? control : control.parent;
            return stick == pointer.position || stick == pointer.delta;
        }

        private static InputGlyphSet GetMostRecentGlyphSet()
        {
            InputDevice latest = null;
            foreach (InputDevice device in InputSystem.devices)
            {
                if (device is not (Keyboard or Mouse or Gamepad))
                    continue;

                if (latest == null || device.lastUpdateTime > latest.lastUpdateTime)
                    latest = device;
            }

            return latest == null ? InputGlyphSet.None : PlayerInputGlyphResolver.GetGlyphSet(latest);
        }
    }
}
