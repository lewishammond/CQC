namespace CQC.Settings
{
    // Plain enums used by GameSettings choice rows. The order here is the order shown in the menu; option labels are
    // the UI String Table keys listed on each field's [SettingChoice].

    public enum DisplayModeSetting
    {
        Fullscreen,
        Borderless,
        Windowed,
    }

    /// <summary>Sets Particles, Debris and Heavy effects together. Changing one of those by hand makes it Custom.</summary>
    public enum QualityPresetSetting
    {
        Low,
        Medium,
        High,
        Ultra,
        Custom,
    }

    /// <summary>Night squeezes loud and quiet sounds closer together (for low volume / late play).</summary>
    public enum AudioOutputSetting
    {
        Normal,
        Night,
    }

    public enum ButtonPromptSetting
    {
        Auto,
        Xbox,
        PlayStation,
        Switch,
        Keyboard,
    }

    public enum ColourBlindSetting
    {
        Default,
        Protanopia,
        Deuteranopia,
        Tritanopia,
    }
}
