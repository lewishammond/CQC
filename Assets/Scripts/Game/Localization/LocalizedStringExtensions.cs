using System.Globalization;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace CQC.Game.Localization
{
    /// <summary>
    /// Resolves <see cref="LocalizedString"/> references to text. All player-visible text lives in the String Tables
    /// (Window > Asset Management > Localization Tables); code only holds references to entries.
    /// </summary>
    public static class LocalizedStringExtensions
    {
        /// <summary>True when the reference points at a table entry.</summary>
        public static bool IsSet(this LocalizedString text) => text != null && !text.IsEmpty;

        /// <summary>The entry's text in the current locale, or an empty string when no entry is set.</summary>
        public static string Resolve(this LocalizedString text) =>
            text.IsSet() ? Lookup(text.TableReference, text.TableEntryReference, null) : string.Empty;

        /// <summary>The entry's text with <paramref name="args"/> applied ({0}, {1}… or Smart String placeholders).</summary>
        public static string Resolve(this LocalizedString text, params object[] args) =>
            text.IsSet() ? Lookup(text.TableReference, text.TableEntryReference, args) : string.Empty;

        /// <summary>Upper-cases <paramref name="text"/> with the current locale's casing rules (e.g. Turkish dotted i).</summary>
        public static string ToUpperForLocale(this string text)
        {
            var culture = CurrentLocale?.Identifier.CultureInfo;
            return text.ToUpper(culture ?? CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// The selected locale, or the project locale (English) when none is selected yet — which is the case in
        /// Edit mode unless one is picked in Localization Scene Controls.
        /// </summary>
        internal static Locale CurrentLocale => LocalizationSettings.SelectedLocale ?? LocalizationSettings.ProjectLocale;

        internal static string Lookup(TableReference table, TableEntryReference entry, object[] args) =>
            args == null || args.Length == 0
                ? LocalizationSettings.StringDatabase.GetLocalizedString(table, entry, CurrentLocale)
                : LocalizationSettings.StringDatabase.GetLocalizedString(table, entry, args, CurrentLocale);
    }
}
