using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CQC.Game.Localization;
using NUnit.Framework;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Localization;

namespace CQC.Game.Localization.Tests
{
    [NoAutoStaticsCleanup] // Immutable lookup data only.
    public class LocalizationTests
    {
        // Content fields that may be left empty on purpose.
        private static readonly HashSet<string> OptionalFields = new() { "extendedDescriptionText" };

        private static readonly string[] ContentTypes = { "Map", "MapVariant", "GameModeDescription", "ShipDefinition" };

        [Test]
        public void StringTableCollections_UiAndContentExist()
        {
            Assert.That(LocalizationEditorSettings.GetStringTableCollection(TextTables.UI), Is.Not.Null);
            Assert.That(LocalizationEditorSettings.GetStringTableCollection(TextTables.Content), Is.Not.Null);
        }

        [Test]
        public void StringTables_HaveNoEmptyEntries()
        {
            var gaps = new List<string>();
            foreach (var collection in LocalizationEditorSettings.GetStringTableCollections())
            {
                foreach (var key in collection.SharedData.Entries)
                {
                    foreach (var table in collection.StringTables)
                    {
                        var entry = table.GetEntry(key.Id);
                        if (entry == null || string.IsNullOrEmpty(entry.Value))
                            gaps.Add($"{collection.TableCollectionName}/{table.LocaleIdentifier.Code}/{key.Key}");
                    }
                }
            }
            Assert.That(gaps, Is.Empty);
        }

        [Test]
        public void EveryLocale_HasATranslationForEveryEnglishEntry()
        {
            // The pseudo-locale is generated from English at runtime and has no tables.
            var locales = LocalizationEditorSettings.GetLocales().Where(l => l.Identifier.Code != "en-XA").ToList();
            Assert.That(locales, Is.Not.Empty);

            var gaps = new List<string>();
            foreach (var collection in LocalizationEditorSettings.GetStringTableCollections())
            {
                foreach (var locale in locales)
                {
                    var table = collection.GetTable(locale.Identifier) as UnityEngine.Localization.Tables.StringTable;
                    if (table == null)
                    {
                        gaps.Add($"{collection.TableCollectionName}/{locale.Identifier.Code}: no table");
                        continue;
                    }
                    foreach (var key in collection.SharedData.Entries)
                    {
                        if (string.IsNullOrWhiteSpace(table.GetEntry(key.Id)?.Value))
                            gaps.Add($"{collection.TableCollectionName}/{locale.Identifier.Code}/{key.Key}");
                    }
                }
            }
            Assert.That(gaps, Is.Empty, "Every locale needs every English string. Run the cqc-localise skill for the missing languages.");
        }

        [Test]
        public void ContentAssets_TextFieldsPointAtTableEntries()
        {
            var unset = new List<string>();
            foreach (var typeName in ContentTypes)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:" + typeName, new[] { "Assets/Data" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var asset = AssetDatabase.LoadMainAssetAtPath(path);
                    if (asset == null || asset.GetType().Name != typeName)
                        continue;
                    var it = new SerializedObject(asset).GetIterator();
                    while (it.Next(true))
                    {
                        if (it.isArray || it.propertyType != SerializedPropertyType.Generic || it.type != "LocalizedString" || OptionalFields.Contains(it.name))
                            continue;
                        if (it.boxedValue is UnityEngine.Localization.LocalizedString text && text.IsEmpty)
                            unset.Add($"{path} :: {it.propertyPath}");
                    }
                }
            }
            Assert.That(unset, Is.Empty, "Pick (or + create) a table entry for each field.");
        }

        [Test]
        public void RuntimeScripts_DoNotAssignLiteralText()
        {
            // A string literal assigned to .text / passed to SetText whose fixed part (outside {holes}) has letters.
            var assignment = new Regex(@"\.(text\s*=|SetText\()\s*\$?""(?<literal>[^""]*)""");
            var holes = new Regex(@"\{[^}]*\}");
            // Rich-text tags such as <b> or <color=#{c}> are markup, not player text.
            var tags = new Regex(@"<[^>]*>");
            var offenders = new List<string>();
            foreach (var root in new[] { "Assets/Scripts/Game", "Assets/Scripts/Menu" })
            {
                foreach (var file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
                {
                    var normalized = file.Replace('\\', '/');
                    if (normalized.Contains("/Editor/") || normalized.Contains("/Playtest/") || normalized.Contains("/Debug/"))
                        continue;
                    var lines = File.ReadAllLines(file);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        foreach (Match match in assignment.Matches(lines[i]))
                        {
                            var fixedText = tags.Replace(holes.Replace(match.Groups["literal"].Value, string.Empty), string.Empty);
                            if (fixedText.Any(char.IsLetter))
                                offenders.Add($"{normalized}:{i + 1}: {lines[i].Trim()}");
                        }
                    }
                }
            }
            Assert.That(offenders, Is.Empty, "Put the text in a String Table and resolve a LocalizedString instead.");
        }
    }
}
