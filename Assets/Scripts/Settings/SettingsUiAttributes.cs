using System;

namespace CQC.Settings
{
    /// <summary>Puts a setting in a settings-menu category. <paramref name="labelKey"/> is a UI String Table key; categories sort by <paramref name="order"/>.</summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class SettingCategoryAttribute : Attribute
    {
        public SettingCategoryAttribute(string labelKey, int order = 0)
        {
            LabelKey = labelKey;
            Order = order;
        }

        public string LabelKey { get; }
        public int Order { get; }
    }

    /// <summary>Base for the widget attributes. A field with no widget attribute is not shown in the menu.</summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public abstract class SettingWidgetAttribute : Attribute
    {
        protected SettingWidgetAttribute(string labelKey, int order)
        {
            LabelKey = labelKey;
            Order = order;
        }

        /// <summary>UI String Table key for the row label.</summary>
        public string LabelKey { get; }

        /// <summary>Row order inside the category.</summary>
        public int Order { get; }
    }

    /// <summary>A float or int slider. Shown to the player as a percentage when <see cref="Percent"/> is set.</summary>
    public sealed class SettingSliderAttribute : SettingWidgetAttribute
    {
        public SettingSliderAttribute(string labelKey, float min, float max, float step, int order = 0, bool percent = false)
            : base(labelKey, order)
        {
            Min = min;
            Max = max;
            Step = step;
            Percent = percent;
        }

        public float Min { get; }
        public float Max { get; }
        public float Step { get; }
        public bool Percent { get; }

        /// <summary>Optional UI String Table key shown instead of the number at <see cref="Max"/> (e.g. "Uncapped").</summary>
        public string MaxLabelKey { get; set; }
    }

    /// <summary>An on/off bool.</summary>
    public sealed class SettingToggleAttribute : SettingWidgetAttribute
    {
        public SettingToggleAttribute(string labelKey, int order = 0) : base(labelKey, order) { }
    }

    /// <summary>An enum (or int) picked from a list. <paramref name="optionKeys"/> are UI String Table keys, one per value.</summary>
    public sealed class SettingChoiceAttribute : SettingWidgetAttribute
    {
        public SettingChoiceAttribute(string labelKey, int order, params string[] optionKeys) : base(labelKey, order)
        {
            OptionKeys = optionKeys ?? Array.Empty<string>();
        }

        public string[] OptionKeys { get; }
    }

    /// <summary>
    /// A string picked from a list only known at runtime (resolutions, monitors, languages). The owning system
    /// registers the list under <paramref name="providerId"/> with <see cref="SettingOptionProviders.Register"/>.
    /// </summary>
    public sealed class SettingDynamicChoiceAttribute : SettingWidgetAttribute
    {
        public SettingDynamicChoiceAttribute(string labelKey, string providerId, int order = 0) : base(labelKey, order)
        {
            ProviderId = providerId;
        }

        public string ProviderId { get; }
    }

    /// <summary>
    /// A row that opens a screen instead of stepping a value (e.g. rebinding). The field holds the screen's data
    /// (a string); <paramref name="actionId"/> tells the menu which screen to open.
    /// </summary>
    public sealed class SettingActionAttribute : SettingWidgetAttribute
    {
        public SettingActionAttribute(string labelKey, string actionId, int order = 0) : base(labelKey, order)
        {
            ActionId = actionId;
        }

        public string ActionId { get; }
    }

    /// <summary>
    /// After the player changes this setting the menu asks "Keep these settings?" with a countdown, and puts the old
    /// value back if they don't answer (display mode, resolution, monitor).
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class SettingRequiresConfirmAttribute : Attribute { }
}
