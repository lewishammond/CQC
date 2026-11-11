using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs
{
    /// <summary>
    /// Whether a pointer-enter event should count as hover. While a gamepad was the last device used, a mouse that merely
    /// rests under a button (or has a button slide beneath it) is ignored, so the pad's selection is the only highlight.
    /// Real mouse movement counts again straight away.
    /// </summary>
    public static class PointerHover
    {
        /// <summary>True unless a gamepad is the last used device and the mouse didn't move this frame.</summary>
        public static bool Allowed
        {
            get
            {
                if (LastUsedInputDevice.Current == InputGlyphSet.KeyboardMouse)
                    return true;
                Mouse mouse = Mouse.current;
                return mouse != null && mouse.delta.ReadValue().sqrMagnitude > 0f;
            }
        }
    }
}
