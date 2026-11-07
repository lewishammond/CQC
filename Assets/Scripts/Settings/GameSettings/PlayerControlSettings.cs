namespace CQC.Settings
{
    /// <summary>
    /// Controls for one pad (or the keyboard), saved in Controls.xml by <see cref="ControlProfiles"/>. There is one
    /// default set; any pad can keep its own copy instead. Shown on the menu's Controls tab like <see cref="GameSettings"/>.
    /// Put nothing but setting fields in this class (the Settings Editor rewrites its body).
    /// </summary>
    [SettingsDefinition(1)]
    public sealed class PlayerControlSettings
    {
        // <generated-settings> Rewritten by CQC/Windows/Settings Editor. Hand edits are fine; keep the same attribute pattern.
        // Settings.Category.Controls
        [SettingCategory("Settings.Category.Controls", 2)]
        [SettingSlider("Settings.MoveDeadZone", 0f, 0.5f, 0.05f, 10, true)]
        public float MoveDeadZone = 0f;

        [SettingCategory("Settings.Category.Controls", 2)]
        [SettingSlider("Settings.AimDeadZone", 0f, 0.5f, 0.05f, 11, true)]
        public float AimDeadZone = 0f;

        [SettingCategory("Settings.Category.Controls", 2)]
        [SettingToggle("Settings.ToggleFire", 12)]
        public bool ToggleFire = false;

        [SettingCategory("Settings.Category.Controls", 2)]
        [SettingSlider("Settings.Rumble", 0f, 1f, 0.1f, 13, true)]
        public float Rumble = 1f;

        [SettingCategory("Settings.Category.Controls", 2)]
        [SettingAction("Settings.RebindKeyboard", "rebind.Keyboard&Mouse", 14)]
        public string KeyboardBindings = "";

        [SettingCategory("Settings.Category.Controls", 2)]
        [SettingAction("Settings.RebindGamepad", "rebind.Gamepad", 15)]
        public string GamepadBindings = "";
        // </generated-settings>
    }
}
