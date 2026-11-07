using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Settings
{
    /// <summary>Platforms a setting can be limited to with <see cref="SettingPlatformsAttribute"/>.</summary>
    [Flags]
    public enum SettingPlatform
    {
        None = 0,
        Windows = 1 << 0,
        Mac = 1 << 1,
        Linux = 1 << 2,
        SteamDeck = 1 << 3,
        Switch = 1 << 4,
        PlayStation = 1 << 5,
        Xbox = 1 << 6,
        All = Windows | Mac | Linux | SteamDeck | Switch | PlayStation | Xbox,
    }

    /// <summary>
    /// Shows a setting in the menu only on the given platforms. Works with any widget. The value is still loaded and
    /// saved everywhere, so the XML stays the same on every platform. A field without this attribute shows everywhere.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class SettingPlatformsAttribute : Attribute
    {
        public SettingPlatformsAttribute(SettingPlatform platforms) => Platforms = platforms;

        public SettingPlatform Platforms { get; }
    }

    /// <summary>The platform the game is running on, for <see cref="SettingPlatformsAttribute"/>.</summary>
    [AutoStaticsCleanup]
    public static partial class SettingPlatforms
    {
        private static SettingPlatform? s_Override;

        /// <summary>The running platform. Steam Deck is detected at runtime (Steam sets <c>SteamDeck=1</c>).</summary>
        public static SettingPlatform Current => s_Override ?? Detect();

        /// <summary>Pretend to be another platform (tests, Editor previews). Pass null to stop.</summary>
        public static void Override(SettingPlatform? platform) => s_Override = platform;

        public static bool IsShown(SettingPlatformsAttribute attribute, SettingPlatform platform) =>
            attribute == null || (attribute.Platforms & platform) != 0;

        private static SettingPlatform Detect()
        {
            if (Environment.GetEnvironmentVariable("SteamDeck") == "1")
                return SettingPlatform.SteamDeck;
            switch (Application.platform) {
                case RuntimePlatform.WindowsPlayer:
                case RuntimePlatform.WindowsEditor:
                    return SettingPlatform.Windows;
                case RuntimePlatform.OSXPlayer:
                case RuntimePlatform.OSXEditor:
                    return SettingPlatform.Mac;
                case RuntimePlatform.LinuxPlayer:
                case RuntimePlatform.LinuxEditor:
                    return SettingPlatform.Linux;
                case RuntimePlatform.Switch:
                    return SettingPlatform.Switch;
                case RuntimePlatform.PS4:
                case RuntimePlatform.PS5:
                    return SettingPlatform.PlayStation;
                case RuntimePlatform.GameCoreXboxSeries:
                case RuntimePlatform.GameCoreXboxOne:
                    return SettingPlatform.Xbox;
                default:
                    return SettingPlatform.Windows;
            }
        }
    }
}
