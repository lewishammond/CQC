namespace CQC.Settings
{
    /// <summary>
    /// The player's settings, saved as GameSettings.xml. A public field with a widget attribute
    /// (<see cref="SettingSliderAttribute"/>, <see cref="SettingToggleAttribute"/>, <see cref="SettingChoiceAttribute"/>)
    /// shows up in the settings menu under its <see cref="SettingCategoryAttribute"/>. Apply a value by listening to
    /// <see cref="GameSettingsHub.Subscribe"/>. Add settings with CQC/Windows/Settings Editor or by hand.
    /// </summary>
    [SettingsDefinition(3)]
    public sealed class GameSettings
    {
        // <settings:Audio>
        [SettingCategory("Settings.Category.Audio", 0)]
        [SettingSlider("Settings.MasterVolume", 0f, 1f, 0.05f, 0, true)]
        public float MasterVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 0)]
        [SettingSlider("Settings.MusicVolume", 0f, 1f, 0.05f, 1, true)]
        public float MusicVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 0)]
        [SettingSlider("Settings.SfxVolume", 0f, 1f, 0.05f, 2, true)]
        public float SfxVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 0)]
        [SettingSlider("Settings.UiVolume", 0f, 1f, 0.05f, 3, true)]
        public float UiVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 0)]
        [SettingSlider("Settings.AnnouncerVolume", 0f, 1f, 0.05f, 4, true)]
        public float AnnouncerVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 0)]
        [SettingSlider("Settings.AmbienceVolume", 0f, 1f, 0.05f, 5, true)]
        public float AmbienceVolume = 1f;
        // </settings:Audio>
    }
}
