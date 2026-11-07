using CQC.Settings;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.UI.InputGlyphs
{
    /// <summary>
    /// The Button prompts setting (Controls tab, Windows only). Xbox / PlayStation / Switch draw every gamepad's
    /// prompts in that style, whatever pad it is. Keyboard shows keyboard prompts only. Auto picks per device.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class ButtonPromptStyle
    {
        /// <summary>The set every gamepad is drawn as, or None for Auto.</summary>
        public static InputGlyphSet GamepadOverride { get; private set; } = InputGlyphSet.None;

        private static ButtonPromptSetting s_Applied = ButtonPromptSetting.Auto;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            GameSettingsHub.Unsubscribe(Apply);
            GameSettingsHub.Subscribe(Apply);
        }

        private static void Apply(GameSettings settings)
        {
            // Only Windows has the menu row; elsewhere the pad's own style is always right.
            var style = SettingPlatforms.Current == SettingPlatform.Windows ? settings.ButtonPrompts : ButtonPromptSetting.Auto;
            if (style == s_Applied)
                return;
            s_Applied = style;
            GamepadOverride = style switch {
                ButtonPromptSetting.Xbox => InputGlyphSet.Xbox,
                ButtonPromptSetting.PlayStation => InputGlyphSet.PlayStation,
                ButtonPromptSetting.Switch => InputGlyphSet.Switch,
                _ => InputGlyphSet.None,
            };
            if (style == ButtonPromptSetting.Keyboard)
                ControlGlyphs.ShowOnlyControlsFor(InputGlyphSet.KeyboardMouse);
            else
                ControlGlyphs.ShowAll(); // also raises ControlsChanged, so prompts redraw in the new style
        }
    }
}
