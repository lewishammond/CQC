using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Settings
{
    /// <summary>One option of a <see cref="SettingDynamicChoiceAttribute"/> row: the stored value and the text shown.</summary>
    public readonly struct SettingOption
    {
        public SettingOption(string value, string label)
        {
            Value = value;
            Label = label;
        }

        /// <summary>Saved in the settings file. Keep it stable (e.g. "2560x1440@165", "fr").</summary>
        public string Value { get; }

        /// <summary>Display text, already localised by the provider.</summary>
        public string Label { get; }
    }

    /// <summary>
    /// Lists for <see cref="SettingDynamicChoiceAttribute"/> rows. The system that owns the value registers a
    /// function that fills the list; the menu calls it each time the row is shown or stepped.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class SettingOptionProviders
    {
        private static readonly Dictionary<string, Action<List<SettingOption>>> s_Providers = new();

        public static void Register(string providerId, Action<List<SettingOption>> fill) => s_Providers[providerId] = fill;

        public static void Unregister(string providerId) => s_Providers.Remove(providerId);

        /// <summary>Clears <paramref name="into"/> and fills it. Empty when nothing is registered under the id.</summary>
        public static void Fill(string providerId, List<SettingOption> into)
        {
            into.Clear();
            if (providerId != null && s_Providers.TryGetValue(providerId, out var fill))
                fill(into);
        }
    }
}
