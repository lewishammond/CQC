using System.Collections.Generic;
using System.Linq;
using System.Text;
using CQC.Game.Localization;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace CQC.Editor.Localization
{
    /// <summary>Finds or creates String Table entries in the project locale for the CQC localisation tools.</summary>
    [NoAutoStaticsCleanup] // Immutable lookup data only.
    internal static class LocalizationTables
    {
        public const string Folder = "Assets/Localization";
        public const string TablesFolder = Folder + "/Tables";
        public const string SourceLocaleCode = "en";

        public static StringTableCollection Get(string tableName)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(tableName);
            if (collection == null)
                throw new System.InvalidOperationException(
                    $"String Table Collection '{tableName}' is missing. Run CQC/Localization/1. Set Up Localization first.");
            return collection;
        }

        public static StringTable SourceTable(StringTableCollection collection)
        {
            var code = LocalizationSettings.ProjectLocale != null ? LocalizationSettings.ProjectLocale.Identifier.Code : SourceLocaleCode;
            var table = collection.StringTables.FirstOrDefault(t => t.LocaleIdentifier.Code == code);
            if (table == null)
                throw new System.InvalidOperationException($"'{collection.TableCollectionName}' has no '{code}' table.");
            return table;
        }

        /// <summary>
        /// The entry holding <paramref name="value"/>: an existing entry with the same source text is reused so shared
        /// words ("Random", "Start") are translated once; otherwise a new entry is added under <paramref name="key"/>.
        /// </summary>
        public static LocalizedString GetOrAdd(StringTableCollection collection, string key, string value, bool smart = false)
        {
            var table = SourceTable(collection);
            foreach (var shared in collection.SharedData.Entries)
            {
                var existing = table.GetEntry(shared.Id);
                if (existing != null && existing.Value == value)
                    return new LocalizedString(collection.TableCollectionNameReference, shared.Id);
            }

            key = UniqueKey(collection, key);
            var entry = table.AddEntry(key, value);
            entry.IsSmart = smart || IsSmartText(value);
            EditorUtility.SetDirty(table);
            EditorUtility.SetDirty(collection.SharedData);
            return new LocalizedString(collection.TableCollectionNameReference, entry.KeyId);
        }

        /// <summary>Adds <paramref name="key"/> with <paramref name="value"/> unless the key already exists.</summary>
        public static bool Seed(StringTableCollection collection, string key, string value)
        {
            if (collection.SharedData.Contains(key))
                return false;
            var table = SourceTable(collection);
            var entry = table.AddEntry(key, value);
            entry.IsSmart = IsSmartText(value);
            EditorUtility.SetDirty(table);
            EditorUtility.SetDirty(collection.SharedData);
            return true;
        }

        public static void Save(params StringTableCollection[] collections)
        {
            foreach (var collection in collections)
                LocalizationEditorSettings.EditorEvents.RaiseCollectionModified(null, collection);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Smart Strings are needed for plural/conditional formatters; plain {0} works without them.</summary>
        public static bool IsSmartText(string value) => value.Contains(":plural:") || value.Contains(":cond:") || value.Contains(":choose(");

        public static string Slug(string text, int maxWords = 4)
        {
            var sb = new StringBuilder();
            int words = 0;
            bool inWord = false, inTag = false;
            foreach (char c in text)
            {
                if (c == '<' || c == '[') { inTag = true; continue; }
                if (c == '>' || c == ']') { inTag = false; continue; }
                if (inTag)
                    continue;
                if (char.IsLetterOrDigit(c))
                {
                    if (!inWord)
                    {
                        if (words == maxWords)
                            break;
                        words++;
                        inWord = true;
                        sb.Append(char.ToUpperInvariant(c));
                        continue;
                    }
                    sb.Append(c);
                }
                else
                {
                    inWord = false;
                }
            }
            return sb.Length > 0 ? sb.ToString() : "Text";
        }

        public static string CleanKeyPart(string part) => new string(part.Where(c => !char.IsWhiteSpace(c)).ToArray());

        private static string UniqueKey(StringTableCollection collection, string key)
        {
            if (!collection.SharedData.Contains(key))
                return key;
            for (int i = 2; ; i++)
            {
                var candidate = $"{key}.{i}";
                if (!collection.SharedData.Contains(candidate))
                    return candidate;
            }
        }

        /// <summary>Asset paths under Assets/ that the tools may edit (vendored and generated folders are skipped).</summary>
        public static IEnumerable<string> ProjectAssetPaths(string filter, params string[] folders)
        {
            return AssetDatabase.FindAssets(filter, folders.Length > 0 ? folders : new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.StartsWith("Assets/3rdParty") && !p.StartsWith("Assets/Plugins") && !p.StartsWith("Assets/Samples")
                            && !p.StartsWith("Assets/TextMesh Pro") && !p.StartsWith(Folder) && !p.Contains("/Devs/")
                            && !p.StartsWith("Assets/AddressableAssetsData"))
                .Distinct();
        }

        public static string TableFor(Object target) =>
            target is ScriptableObject && ContentTypes.Contains(target.GetType().Name) ? TextTables.Content : TextTables.UI;

        private static readonly HashSet<string> ContentTypes = new() { "Map", "MapVariant", "GameModeDescription", "ShipDefinition" };
    }
}
