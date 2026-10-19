using System.Collections.Generic;
using System.IO;
using System.Linq;
using CQC.Game.Localization;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Pseudo;
using UnityEngine.Localization.Settings;

namespace CQC.Editor.Localization
{
    /// <summary>
    /// One-click project setup: Localization Settings, the English and pseudo locales, the UI and Content String
    /// Table Collections, and the shared UI entries code looks up by key (<see cref="TextTables.Ui(string)"/>).
    /// Safe to run again; it only adds what is missing.
    /// </summary>
    [NoAutoStaticsCleanup] // Immutable lookup data only.
    internal static class LocalizationSetup
    {
        private const string PseudoLocaleCode = "en-XA";

        /// <summary>Entries code reads by key. English here is only the starting text; edit it in the UI table.</summary>
        internal static readonly IReadOnlyDictionary<string, string> SharedUiEntries = new Dictionary<string, string>
        {
            ["Release.Demo"] = "Demo",
            ["Release.FullGame"] = "Full Game",
            ["Release.NotAvailableIn"] = "Not available in {0}",
            ["Playlist.IncompatibleReason"] = "Needs {0} players · Playlist: {1}",
            ["Players.Range"] = "{0}-{1}",
            ["Players.RangeExact"] = "{0}",
            ["Players.RangeEmpty"] = "-",
            ["Common.ListSeparator"] = ", ",
            ["Common.ListOr"] = " or ",
            ["Join.ReadyCallsign"] = "callsign {0}",
            ["Loading.Generic"] = "Loading",
            ["Loading.Failed"] = "Failed to Load Game",
            ["Intro.PlayerTag"] = "P{0}",
            ["Intro.BotTag"] = "BOT",
            ["Intro.Go"] = "GO!",
        };

        [MenuItem("CQC/Localization/1. Set Up Localization", priority = 1)]
        public static void Run()
        {
            Directory.CreateDirectory(LocalizationTables.TablesFolder);
            Directory.CreateDirectory(LocalizationTables.Folder + "/Locales");
            AssetDatabase.Refresh();

            var settings = FindOrCreateSettings();
            var english = FindOrCreateLocale(LocalizationTables.SourceLocaleCode, () => Locale.CreateLocale(SystemLanguage.English));
            FindOrCreateLocale(PseudoLocaleCode, CreatePseudoLocale);
            LocalizationSettings.ProjectLocale = english;
            EditorUtility.SetDirty(settings);

            var ui = FindOrCreateCollection(TextTables.UI, english);
            var content = FindOrCreateCollection(TextTables.Content, english);
            foreach (var collection in new[] { ui, content })
            {
                foreach (var table in collection.StringTables)
                    LocalizationEditorSettings.SetPreloadTableFlag(table, true);
            }

            int seeded = SharedUiEntries.Count(pair => LocalizationTables.Seed(ui, pair.Key, pair.Value));
            LocalizationTables.Save(ui, content);
            Debug.Log($"[Localization] Set up: locales {string.Join(", ", LocalizationEditorSettings.GetLocales().Select(l => l.Identifier.Code))}; " +
                      $"tables {TextTables.UI} and {TextTables.Content}; {seeded} shared UI entries added.");
        }

        private static LocalizationSettings FindOrCreateSettings()
        {
            var settings = LocalizationEditorSettings.ActiveLocalizationSettings;
            if (settings != null)
                return settings;

            var guid = AssetDatabase.FindAssets("t:LocalizationSettings", new[] { "Assets" }).FirstOrDefault();
            if (guid != null)
            {
                settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(AssetDatabase.GUIDToAssetPath(guid));
            }
            else
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                settings.name = "Localization Settings";
                AssetDatabase.CreateAsset(settings, LocalizationTables.Folder + "/LocalizationSettings.asset");
            }
            LocalizationEditorSettings.ActiveLocalizationSettings = settings;
            return settings;
        }

        private static Locale FindOrCreateLocale(string code, System.Func<Locale> create)
        {
            var locale = LocalizationEditorSettings.GetLocales().FirstOrDefault(l => l.Identifier.Code == code);
            if (locale != null)
                return locale;

            locale = create();
            if (string.IsNullOrEmpty(locale.name))
                locale.name = locale.LocaleName;
            AssetDatabase.CreateAsset(locale, $"{LocalizationTables.Folder}/Locales/{locale.name} ({code}).asset");
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }

        private static Locale CreatePseudoLocale()
        {
            var pseudo = PseudoLocale.CreatePseudoLocale();
            pseudo.Identifier = new LocaleIdentifier(PseudoLocaleCode);
            pseudo.name = "Pseudo-Locale";
            return pseudo;
        }

        // Only real languages get tables; the pseudo-locale is generated from the English text.
        private static StringTableCollection FindOrCreateCollection(string name, Locale source) =>
            LocalizationEditorSettings.GetStringTableCollection(name)
            ?? LocalizationEditorSettings.CreateStringTableCollection(name, LocalizationTables.TablesFolder, new List<Locale> { source });
    }
}
