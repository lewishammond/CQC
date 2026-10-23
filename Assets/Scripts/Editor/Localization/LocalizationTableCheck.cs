using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;

namespace CQC.Editor.Localization
{
    /// <summary>
    /// Reports String Table entries that are missing or empty in any locale, and translations that dropped an
    /// [Input:...] or &lt;sprite&gt; token or a {n} placeholder from the source text.
    /// </summary>
    [NoAutoStaticsCleanup] // Immutable lookup data only.
    internal static class LocalizationTableCheck
    {
        private static readonly Regex Tokens = new(@"\[Input:[^\]]+\]|\[input\]|<sprite[^>]*>|\{\d+(:[^}]*)?\}");

        [MenuItem("CQC/Localization/Check Tables", priority = 220)]
        public static void RunFromMenu()
        {
            var problems = Run(out int checkedCount);
            if (checkedCount == 0)
                Debug.LogWarning("[Localization] INCONCLUSIVE: no table entries found. Run CQC/Localization/1. Set Up Localization.");
            else if (problems.Count == 0)
                Debug.Log($"[Localization] COMPLETE: {checkedCount} entries checked, no gaps.");
            else
                Debug.LogWarning($"[Localization] {problems.Count} problems in {checkedCount} entries:\n  " + string.Join("\n  ", problems));
        }

        public static List<string> Run(out int checkedCount)
        {
            var problems = new List<string>();
            checkedCount = 0;
            foreach (var collection in LocalizationEditorSettings.GetStringTableCollections())
            {
                var source = LocalizationTables.SourceTable(collection);
                foreach (var key in collection.SharedData.Entries)
                {
                    string sourceText = source.GetEntry(key.Id)?.Value;
                    foreach (var table in collection.StringTables)
                    {
                        checkedCount++;
                        var entry = table.GetEntry(key.Id);
                        string where = $"{collection.TableCollectionName} / {table.LocaleIdentifier.Code} / {key.Key}";
                        if (entry == null || string.IsNullOrEmpty(entry.Value))
                        {
                            problems.Add($"{where}: missing");
                            continue;
                        }
                        if (table == source || sourceText == null)
                            continue;
                        foreach (Match token in Tokens.Matches(sourceText))
                        {
                            if (!entry.Value.Contains(token.Value))
                                problems.Add($"{where}: lost {token.Value}");
                        }
                    }
                }
            }
            return problems;
        }
    }
}
