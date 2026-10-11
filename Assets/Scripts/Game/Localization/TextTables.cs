using UnityEngine.Localization.Settings;

namespace CQC.Game.Localization
{
    /// <summary>
    /// Names of the String Table Collections and lookups for shared entries that no single component owns
    /// (e.g. release names). Prefer a serialized <see cref="UnityEngine.Localization.LocalizedString"/> field when a
    /// component owns the text; use these only for text shared across systems.
    /// </summary>
    public static class TextTables
    {
        /// <summary>Menus, HUD, loading screen and prompts.</summary>
        public const string UI = "UI";

        /// <summary>Game modes, maps, variants and ships.</summary>
        public const string Content = "Content";

        /// <summary>The UI table entry <paramref name="key"/> in the selected locale.</summary>
        public static string Ui(string key) => LocalizedStringExtensions.Lookup(UI, key, null);

        /// <summary>The UI table entry <paramref name="key"/> with <paramref name="args"/> applied.</summary>
        public static string Ui(string key, params object[] args) => LocalizedStringExtensions.Lookup(UI, key, args);
    }
}
