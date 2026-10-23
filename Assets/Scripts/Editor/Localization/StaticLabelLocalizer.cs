using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CQC.Game.Localization;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Localization.Components;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CQC.Editor.Localization
{
    /// <summary>
    /// Binds fixed labels (TextMeshPro and legacy UI Text) in scenes and prefabs to the UI string table with a
    /// <see cref="LocalizeStringEvent"/>. Labels a project script references are left alone: code writes those, so a
    /// LocalizeStringEvent would fight it. Prints every label it skipped and why.
    /// </summary>
    [NoAutoStaticsCleanup] // Editor-only regex and per-script cache.
    internal static class StaticLabelLocalizer
    {
        [MenuItem("CQC/Localization/2. Localize Static Labels", priority = 202)]
        public static void RunFromMenu()
        {
            if (!EditorUtility.DisplayDialog("Localize static labels",
                    "This opens every scene under Assets/Scenes (except Devs) and every prefab, adds a Localize String Event " +
                    "to each fixed label, writes the text into the UI string table, and saves them. It can't be undone " +
                    "automatically (use git). Continue?", "Localize", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Debug.Log(Run());
        }

        public static string Run()
        {
            var ui = LocalizationTables.Get(TextTables.UI);
            var report = new StringBuilder();
            int bound = 0, skipped = 0;
            var setup = EditorSceneManager.GetSceneManagerSetup();

            try
            {
                foreach (var path in LocalizationTables.ProjectAssetPaths("t:Prefab"))
                {
                    var root = PrefabUtility.LoadPrefabContents(path);
                    var result = Process(new[] { root }, System.IO.Path.GetFileNameWithoutExtension(path), ui, report);
                    bound += result.bound;
                    skipped += result.skipped;
                    if (result.bound > 0)
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                    PrefabUtility.UnloadPrefabContents(root);
                }

                foreach (var path in LocalizationTables.ProjectAssetPaths("t:Scene", "Assets/Scenes"))
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var result = Process(scene.GetRootGameObjects(), scene.name, ui, report);
                    bound += result.bound;
                    skipped += result.skipped;
                    if (result.bound > 0)
                        EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                LocalizationTables.Save(ui);
                if (setup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
            }

            return $"[Localization] Bound {bound} static labels to the UI table; skipped {skipped}:\n{report}";
        }

        private static (int bound, int skipped) Process(GameObject[] roots, string context, StringTableCollection ui, StringBuilder report)
        {
            var codeDriven = CodeReferencedObjects(roots);
            int bound = 0, skipped = 0;

            foreach (var root in roots)
            {
                foreach (var label in root.GetComponentsInChildren<Component>(true).Where(c => c is TMP_Text || c is UnityEngine.UI.Text))
                {
                    string text = label is TMP_Text tmp ? tmp.text : ((UnityEngine.UI.Text)label).text;
                    string reason = SkipReason(label, text, codeDriven);
                    if (reason != null)
                    {
                        if (reason.Length > 0)
                        {
                            skipped++;
                            report.AppendLine($"  skip {context} :: {PathOf(label.transform)} \"{Shorten(text)}\" ({reason})");
                        }
                        continue;
                    }

                    var reference = LocalizationTables.GetOrAdd(ui,
                        LocalizationTables.CleanKeyPart($"{context}.{LocalizationTables.Slug(text)}"), text);
                    var localizer = label.gameObject.AddComponent<LocalizeStringEvent>();
                    localizer.StringReference = reference;
                    var setText = (UnityAction<string>)Delegate.CreateDelegate(typeof(UnityAction<string>), label, "set_text");
                    UnityEventTools.AddPersistentListener(localizer.OnUpdateString, setText);
                    localizer.OnUpdateString.SetPersistentListenerState(
                        localizer.OnUpdateString.GetPersistentEventCount() - 1, UnityEventCallState.EditorAndRuntime);
                    EditorUtility.SetDirty(localizer);
                    bound++;
                }
            }
            return (bound, skipped);
        }

        /// <summary>Null to bind; empty to skip silently; otherwise why the label was skipped.</summary>
        private static string SkipReason(Component label, string text, Dictionary<Object, string> codeDriven)
        {
            if (label.GetComponent<LocalizeStringEvent>() != null)
                return string.Empty;
            if (string.IsNullOrWhiteSpace(text) || !text.Any(char.IsLetter))
                return string.Empty;
            // Labels inside a prefab instance are bound on the prefab asset, unless this instance overrides the text.
            if (PrefabUtility.IsPartOfPrefabInstance(label) && !HasTextOverride(label))
                return string.Empty;
            if (codeDriven.TryGetValue(label, out var writer) || codeDriven.TryGetValue(label.gameObject, out writer))
                return "set from code by " + writer;
            return null;
        }

        private static bool HasTextOverride(Component label) =>
            PrefabUtility.GetPropertyModifications(label)?.Any(m => m.target == PrefabUtility.GetCorrespondingObjectFromSource(label)
                                                                    && (m.propertyPath == "m_text" || m.propertyPath == "m_Text")) == true;

        private static readonly Regex WritesText = new(@"\.(text\s*=|SetText\(|Template\s*=|SetContent\()");
        private static readonly Dictionary<MonoScript, bool> s_WritesTextCache = new();

        // Fields that only read a label's layout (e.g. to size a glyph beside it), never its text.
        private static readonly HashSet<string> LayoutOnlyFields = new() { "matchFontSizeOf" };

        /// <summary>
        /// Objects referenced by a project script (CQC / Game assemblies) whose source writes text, mapped to that
        /// script's name. Scripts that only colour, animate or toggle a label don't make it code-driven.
        /// </summary>
        private static Dictionary<Object, string> CodeReferencedObjects(IEnumerable<GameObject> roots)
        {
            var result = new Dictionary<Object, string>();
            foreach (var root in roots)
            {
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null || behaviour is TMP_Text || behaviour is LocalizeStringEvent)
                        continue;
                    string assembly = behaviour.GetType().Assembly.GetName().Name;
                    if (!assembly.StartsWith("CQC") && !assembly.StartsWith("Game") && assembly != "Assembly-CSharp")
                        continue;
                    if (!ScriptWritesText(behaviour))
                        continue;
                    var it = new SerializedObject(behaviour).GetIterator();
                    while (it.Next(true))
                    {
                        if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue != null
                            && !LayoutOnlyFields.Contains(it.name) && !result.ContainsKey(it.objectReferenceValue))
                            result[it.objectReferenceValue] = behaviour.GetType().Name;
                    }
                }
            }
            return result;
        }

        private static bool ScriptWritesText(MonoBehaviour behaviour)
        {
            var script = MonoScript.FromMonoBehaviour(behaviour);
            if (script == null)
                return true;
            if (!s_WritesTextCache.TryGetValue(script, out bool writes))
            {
                // Partial classes split across files: check every .cs next to the script's own file too.
                var path = AssetDatabase.GetAssetPath(script);
                var folder = System.IO.Path.GetDirectoryName(path);
                var typeName = behaviour.GetType().Name;
                writes = WritesText.IsMatch(script.text)
                         || (folder != null && System.IO.Directory.GetFiles(folder, typeName + ".*.cs")
                             .Any(f => WritesText.IsMatch(System.IO.File.ReadAllText(f))));
                s_WritesTextCache[script] = writes;
            }
            return writes;
        }

        private static string PathOf(Transform transform)
        {
            var parts = new List<string>();
            for (var t = transform; t != null; t = t.parent)
                parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        private static string Shorten(string text)
        {
            text = text.Replace("\n", " ");
            return text.Length > 50 ? text.Substring(0, 47) + "..." : text;
        }
    }
}
