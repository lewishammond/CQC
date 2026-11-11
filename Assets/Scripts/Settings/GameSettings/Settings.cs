namespace CQC.Settings
{
    /// <summary>
    /// The player's settings, saved as GameSettings.xml. A public field with a widget attribute shows up in the
    /// settings menu under its <see cref="SettingCategoryAttribute"/>. Apply a value by listening to
    /// <see cref="GameSettingsHub.Subscribe"/>. Add settings with CQC/Windows/Settings Editor or by hand.
    /// Per-pad controls live in <see cref="PlayerControlSettings"/>.
    /// </summary>
    [SettingsDefinition(6)]
    public sealed class GameSettings
    {
        // <generated-settings> Rewritten by CQC/Windows/Settings Editor. Hand edits are fine; keep the same attribute pattern.
        // Settings.Category.Video
        [SettingCategory("Settings.Category.Video", 0)]
        [SettingPlatforms(SettingPlatform.Windows | SettingPlatform.Mac | SettingPlatform.Linux)]
        [SettingRequiresConfirm]
        [SettingChoice("Settings.DisplayMode", 0, "Settings.DisplayMode.Fullscreen", "Settings.DisplayMode.Borderless", "Settings.DisplayMode.Windowed")]
        public global::CQC.Settings.DisplayModeSetting DisplayMode = global::CQC.Settings.DisplayModeSetting.Borderless;

        [SettingCategory("Settings.Category.Video", 0)]
        [SettingPlatforms(SettingPlatform.Windows | SettingPlatform.Mac | SettingPlatform.Linux)]
        [SettingRequiresConfirm]
        [SettingDynamicChoice("Settings.Resolution", "video.resolution", 1)]
        public string Resolution = "";

        [SettingCategory("Settings.Category.Video", 0)]
        [SettingPlatforms(SettingPlatform.Windows | SettingPlatform.Mac | SettingPlatform.Linux)]
        [SettingRequiresConfirm]
        [SettingDynamicChoice("Settings.Monitor", "video.monitor", 2)]
        public string Monitor = "";

        [SettingCategory("Settings.Category.Video", 0)]
        [SettingToggle("Settings.VSync", 3)]
        public bool VSync = true;

        [SettingCategory("Settings.Category.Video", 0)]
        [SettingSlider("Settings.FrameCap", 30f, 240f, 10f, 4, false, MaxLabelKey = "Settings.Uncapped")]
        public int FrameCap = 240;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingChoice("Settings.QualityPreset", 0, "Settings.Quality.Low", "Settings.Quality.Medium", "Settings.Quality.High", "Settings.Quality.Ultra", "Settings.Quality.Custom")]
        public global::CQC.Settings.QualityPresetSetting QualityPreset = global::CQC.Settings.QualityPresetSetting.High;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingSlider("Settings.RenderScale", 0.5f, 1f, 0.05f, 1, true)]
        public float RenderScale = 1f;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingSlider("Settings.ParticleDensity", 0.25f, 1f, 0.05f, 2, true)]
        public float ParticleDensity = 1f;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingSlider("Settings.DebrisDensity", 0.25f, 1f, 0.05f, 3, true)]
        public float DebrisDensity = 1f;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingSlider("Settings.BloomIntensity", 0f, 1.5f, 0.1f, 4, true)]
        public float BloomIntensity = 1f;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingToggle("Settings.SmoothBloom", 5)]
        public bool SmoothBloom = true;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingToggle("Settings.ChromaticAberration", 6)]
        public bool ChromaticAberration = true;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingToggle("Settings.FilmGrain", 7)]
        public bool FilmGrain = true;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingToggle("Settings.LensDistortion", 8)]
        public bool LensDistortion = true;

        [SettingCategory("Settings.Category.Graphics", 1)]
        [SettingSlider("Settings.Brightness", 0.5f, 1.5f, 0.05f, 9, true)]
        public float Brightness = 1f;

        [SettingCategory("Settings.Category.Video", 0)]
        [SettingToggle("Settings.ShowFps", 5)]
        public bool ShowFps = false;

        // Settings.Category.Audio
        [SettingCategory("Settings.Category.Audio", 2)]
        [SettingSlider("Settings.MasterVolume", 0f, 1f, 0.05f, 0, true)]
        public float MasterVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 2)]
        [SettingSlider("Settings.MusicVolume", 0f, 1f, 0.05f, 1, true)]
        public float MusicVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 2)]
        [SettingSlider("Settings.SfxVolume", 0f, 1f, 0.05f, 2, true)]
        public float SfxVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 2)]
        [SettingSlider("Settings.UiVolume", 0f, 1f, 0.05f, 3, true)]
        public float UiVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 2)]
        [SettingSlider("Settings.AnnouncerVolume", 0f, 1f, 0.05f, 4, true)]
        public float AnnouncerVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 2)]
        [SettingSlider("Settings.AmbienceVolume", 0f, 1f, 0.05f, 5, true)]
        public float AmbienceVolume = 1f;

        [SettingCategory("Settings.Category.Audio", 2)]
        [SettingToggle("Settings.MuteWhenUnfocused", 6)]
        public bool MuteWhenUnfocused = true;

        [SettingCategory("Settings.Category.Audio", 2)]
        [SettingChoice("Settings.AudioOutput", 7, "Settings.AudioOutput.Normal", "Settings.AudioOutput.Night")]
        public global::CQC.Settings.AudioOutputSetting AudioOutput = global::CQC.Settings.AudioOutputSetting.Normal;

        // Settings.Category.Controls
        [SettingCategory("Settings.Category.Controls", 3)]
        [SettingToggle("Settings.PauseOnDisconnect", 0)]
        public bool PauseOnDisconnect = true;

        [SettingCategory("Settings.Category.Controls", 3)]
        [SettingPlatforms(SettingPlatform.Windows)]
        [SettingChoice("Settings.ButtonPrompts", 1, "Settings.ButtonPrompts.Auto", "Settings.ButtonPrompts.Xbox", "Settings.ButtonPrompts.PlayStation", "Settings.ButtonPrompts.Switch", "Settings.ButtonPrompts.Keyboard")]
        public global::CQC.Settings.ButtonPromptSetting ButtonPrompts = global::CQC.Settings.ButtonPromptSetting.Auto;

        // Settings.Category.Accessibility
        [SettingCategory("Settings.Category.Accessibility", 4)]
        [SettingSlider("Settings.ScreenShake", 0f, 1f, 0.05f, 0, true)]
        public float ScreenShake = 1f;

        [SettingCategory("Settings.Category.Accessibility", 4)]
        [SettingSlider("Settings.ScreenFlash", 0f, 1f, 0.05f, 1, true)]
        public float ScreenFlash = 1f;

        [SettingCategory("Settings.Category.Accessibility", 4)]
        [SettingChoice("Settings.ColourBlind", 2, "Settings.ColourBlind.Off", "Settings.ColourBlind.Protanopia", "Settings.ColourBlind.Deuteranopia", "Settings.ColourBlind.Tritanopia")]
        public global::CQC.Settings.ColourBlindSetting ColourBlind = global::CQC.Settings.ColourBlindSetting.Default;

        [SettingCategory("Settings.Category.Accessibility", 4)]
        [SettingToggle("Settings.ReduceMotion", 3)]
        public bool ReduceMotion = false;

        // Settings.Category.Hud
        [SettingCategory("Settings.Category.Hud", 5)]
        [SettingSlider("Settings.HudScale", 0.9f, 1.1f, 0.05f, 0, true)]
        public float HudScale = 1f;

        [SettingCategory("Settings.Category.Hud", 5)]
        [SettingSlider("Settings.HudOpacity", 0.25f, 1f, 0.05f, 1, true)]
        public float HudOpacity = 1f;

        [SettingCategory("Settings.Category.Hud", 5)]
        [SettingToggle("Settings.DamageNumbers", 2)]
        public bool DamageNumbers = true;

        [SettingCategory("Settings.Category.Hud", 5)]
        [SettingToggle("Settings.MinimapCentreThreePlayers", 3)]
        public bool MinimapCentreThreePlayers = false;

        // Settings.Category.Language
        [SettingCategory("Settings.Category.Language", 6)]
        [SettingDynamicChoice("Settings.Language", "language", 0)]
        public string Language = "";
        // </generated-settings>
    }
}
