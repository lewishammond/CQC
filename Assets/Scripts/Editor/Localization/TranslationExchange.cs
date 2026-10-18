using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace CQC.Editor.Localization
{
    /// <summary>
    /// File-based hand-off for the cqc-localise skill. <see cref="Export"/> writes the English entries a target language
    /// still needs; <see cref="Import"/> validates and writes finished translations into that language's String Tables.
    /// English is never modified. A manifest per language records which English text each translation was made from,
    /// so changed English shows up as stale and hand-edited translations are never silently overwritten.
    /// </summary>
    [NoAutoStaticsCleanup] // Immutable lookup data only.
    public static class TranslationExchange
    {
        public const string WorkFolder = "Temp/Localise";
        public const string ManifestFolder = LocalizationTables.Folder + "/Translations";

        private static readonly Regex InputTokens = new(@"\[Input:[^\]]+\]|\[input\]");
        private static readonly Regex Tags = new(@"</?[a-zA-Z][^>]*>");

        [Serializable]
        public class SourceEntry
        {
            public string table;
            public string key;
            public string english;
            public bool smart;
            /// <summary>new, stale (English changed), edited (changed by hand since last import) or current.</summary>
            public string status;
            public string existing;
        }

        [Serializable]
        public class SourceFile
        {
            public string locale;
            public List<SourceEntry> entries = new();
        }

        [Serializable]
        public class TranslationEntry
        {
            public string table;
            public string key;
            public string translation;
        }

        [Serializable]
        public class TranslationFile
        {
            public string locale;
            public List<TranslationEntry> entries = new();
        }

        [Serializable]
        private class ManifestEntry
        {
            public string table;
            public string key;
            public string sourceHash;
            public string writtenHash;
        }

        [Serializable]
        private class Manifest
        {
            public List<ManifestEntry> entries = new();
        }

        /// <summary>Path of the file <see cref="Export"/> writes for <paramref name="localeCode"/>.</summary>
        public static string SourcePath(string localeCode) => $"{WorkFolder}/{localeCode}/source.json";

        /// <summary>Path of the file <see cref="Import"/> reads for <paramref name="localeCode"/>.</summary>
        public static string TranslationsPath(string localeCode) => $"{WorkFolder}/{localeCode}/translations.json";

        /// <summary>
        /// Writes <see cref="SourcePath"/>: every English entry that is new or stale for the language, plus edited ones
        /// when <paramref name="includeEdited"/> is set. <paramref name="includeCurrent"/> adds up-to-date entries too.
        /// Returns a one-line summary.
        /// </summary>
        public static string Export(string localeCode, bool includeEdited = false, bool includeCurrent = false)
        {
            var manifest = LoadManifest(localeCode);
            var file = new SourceFile { locale = localeCode };
            var counts = new Dictionary<string, int>();

            foreach (var collection in LocalizationEditorSettings.GetStringTableCollections())
            {
                var source = LocalizationTables.SourceTable(collection);
                var target = collection.GetTable(localeCode) as StringTable;
                foreach (var shared in collection.SharedData.Entries)
                {
                    var english = source.GetEntry(shared.Id);
                    if (english == null || string.IsNullOrEmpty(english.Value))
                        continue;

                    string existing = target?.GetEntry(shared.Id)?.Value;
                    string status = Classify(manifest, collection.TableCollectionName, shared.Key, english.Value, existing);
                    counts[status] = counts.GetValueOrDefault(status) + 1;
                    if (status == "current" && !includeCurrent || status == "edited" && !includeEdited)
                        continue;

                    file.entries.Add(new SourceEntry
                    {
                        table = collection.TableCollectionName,
                        key = shared.Key,
                        english = english.Value,
                        smart = english.IsSmart,
                        status = status,
                        existing = existing,
                    });
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(SourcePath(localeCode))!);
            File.WriteAllText(SourcePath(localeCode), JsonUtility.ToJson(file, true), new UTF8Encoding(false));
            string summary = string.Join(", ", counts.OrderBy(p => p.Key).Select(p => $"{p.Value} {p.Key}"));
            return $"Exported {file.entries.Count} entries to {SourcePath(localeCode)} ({summary}).";
        }

        /// <summary>
        /// Writes <see cref="TranslationsPath"/> into the language's tables, creating the locale and its tables when
        /// missing. Entries whose placeholders, [Input:] tokens or rich-text tags differ from English are rejected.
        /// Returns a report; rejected lines start with "REJECTED".
        /// </summary>
        public static string Import(string localeCode)
        {
            var file = JsonUtility.FromJson<TranslationFile>(File.ReadAllText(TranslationsPath(localeCode)));
            if (file == null || file.locale != localeCode)
                throw new InvalidOperationException($"{TranslationsPath(localeCode)} is missing or is for another locale.");

            var locale = FindOrCreateLocale(localeCode);
            var manifest = LoadManifest(localeCode);
            var report = new List<string>();
            var touched = new HashSet<StringTableCollection>();
            int written = 0;

            foreach (var item in file.entries)
            {
                var collection = LocalizationTables.Get(item.table);
                var source = LocalizationTables.SourceTable(collection);
                var shared = collection.SharedData.GetEntry(item.key);
                var english = shared == null ? null : source.GetEntry(shared.Id);
                if (english == null)
                {
                    report.Add($"REJECTED {item.table}/{item.key}: no such English entry");
                    continue;
                }
                if (string.IsNullOrWhiteSpace(item.translation))
                {
                    report.Add($"REJECTED {item.table}/{item.key}: empty translation");
                    continue;
                }
                string mismatch = FindTokenMismatch(english.Value, item.translation);
                if (mismatch != null)
                {
                    report.Add($"REJECTED {item.table}/{item.key}: {mismatch}");
                    continue;
                }

                var table = (collection.GetTable(localeCode) as StringTable) ?? (StringTable)collection.AddNewTable(locale.Identifier);
                var entry = table.AddEntry(shared.Id, item.translation);
                entry.IsSmart = english.IsSmart;
                EditorUtility.SetDirty(table);
                touched.Add(collection);
                Record(manifest, item.table, item.key, english.Value, item.translation);
                written++;
            }

            LocalizationTables.Save(touched.ToArray());
            SaveManifest(localeCode, manifest);
            report.Insert(0, $"Imported {written} of {file.entries.Count} entries for {localeCode}.");
            return string.Join("\n", report);
        }

        /// <summary>Null when <paramref name="translation"/> keeps every placeholder, input token and tag of <paramref name="english"/>.</summary>
        public static string FindTokenMismatch(string english, string translation)
        {
            var checks = new (string Name, List<string> Expected, List<string> Actual)[]
            {
                ("placeholder", TopLevelArguments(english), TopLevelArguments(translation)),
                ("input token", Matches(InputTokens, english), Matches(InputTokens, translation)),
                ("rich-text tag", Matches(Tags, english), Matches(Tags, translation)),
            };
            foreach (var (name, expected, actual) in checks)
            {
                if (!expected.SequenceEqual(actual))
                    return $"{name}s differ (English: {string.Join(" ", expected)} / translation: {string.Join(" ", actual)})";
            }
            return null;
        }

        private static List<string> Matches(Regex regex, string text) =>
            regex.Matches(text).Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal).ToList();

        /// <summary>
        /// The argument (e.g. "0" in "{0:plural:{} a|{} b}") of each top-level {...} group. Plural forms nest "{}" and
        /// vary in count per language, so only the outer argument is compared.
        /// </summary>
        private static List<string> TopLevelArguments(string text)
        {
            var found = new List<string>();
            int depth = 0, start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{')
                {
                    if (depth++ == 0)
                        start = i + 1;
                }
                else if (text[i] == '}' && depth > 0 && --depth == 0)
                {
                    int end = i;
                    int colon = text.IndexOf(':', start, end - start);
                    found.Add("{" + text.Substring(start, (colon < 0 ? end : colon) - start) + "}");
                }
            }
            found.Sort(StringComparer.Ordinal);
            return found;
        }

        private static string Classify(Manifest manifest, string table, string key, string english, string existing)
        {
            if (string.IsNullOrEmpty(existing))
                return "new";
            var record = manifest.entries.FirstOrDefault(e => e.table == table && e.key == key);
            if (record == null || record.writtenHash != Hash(existing))
                return "edited";
            return record.sourceHash == Hash(english) ? "current" : "stale";
        }

        private static void Record(Manifest manifest, string table, string key, string english, string written)
        {
            var record = manifest.entries.FirstOrDefault(e => e.table == table && e.key == key);
            if (record == null)
                manifest.entries.Add(record = new ManifestEntry { table = table, key = key });
            record.sourceHash = Hash(english);
            record.writtenHash = Hash(written);
        }

        private static string Hash(string text)
        {
            using var sha = SHA1.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 12);
        }

        private static string ManifestPath(string localeCode) => $"{ManifestFolder}/{localeCode}.json";

        private static Manifest LoadManifest(string localeCode)
        {
            string path = ManifestPath(localeCode);
            return File.Exists(path) ? JsonUtility.FromJson<Manifest>(File.ReadAllText(path)) : new Manifest();
        }

        private static void SaveManifest(string localeCode, Manifest manifest)
        {
            Directory.CreateDirectory(ManifestFolder);
            File.WriteAllText(ManifestPath(localeCode), JsonUtility.ToJson(manifest, true), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ManifestPath(localeCode));
        }

        private static Locale FindOrCreateLocale(string code)
        {
            var locale = LocalizationEditorSettings.GetLocales().FirstOrDefault(l => l.Identifier.Code == code);
            if (locale != null)
                return locale;

            locale = Locale.CreateLocale(new LocaleIdentifier(code));
            locale.name = locale.LocaleName;
            Directory.CreateDirectory(LocalizationTables.Folder + "/Locales");
            AssetDatabase.CreateAsset(locale, $"{LocalizationTables.Folder}/Locales/{locale.name} ({code}).asset");
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }
    }
}
