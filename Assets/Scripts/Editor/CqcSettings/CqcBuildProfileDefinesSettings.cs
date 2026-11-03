using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Profile;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Build Profile component displayed from the Build Profile window's Add Settings menu.
/// </summary>
internal class CqcBuildProfileDefinesSettings : ScriptableObject
{
    [BuildProfileSettingsProvider(typeof(CqcBuildProfileDefinesSettings))]
    static BuildProfileSettingsProvider createProvider() => new BuildProfileSettingsProvider("CQC Defines")
    {
        canAddSetting = static (BuildProfile profile) =>
        {
            return profile != null;
        },
        hasCustomEditor = true,
        tooltip = "Enable or disable CQC_ scripting defines for this Build Profile."
    };

    // Unity currently restricts Build Profile settings providers to registry packages. This injects
    // this project-local provider into the internal menu cache after every domain reload.
    internal static void AddToInternalProviderCache()
    {
        const string dataProviderTypeName =
            "UnityEditor.Build.Profile.Handlers.AddSettingsDataProvider, UnityEditor.BuildProfileModule";
        const string genericProviderTypeName =
            "UnityEditor.Build.Profile.Elements.ScriptableObjectSettingsProvider`1, UnityEditor.BuildProfileModule";

        var dataProviderType = Type.GetType(dataProviderTypeName);
        var genericProviderType = Type.GetType(genericProviderTypeName);
        if (dataProviderType == null || genericProviderType == null)
            return;

        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(dataProviderType.TypeHandle);
        var cacheField = dataProviderType.GetField("s_GenericSettingProviders",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        if (cacheField?.GetValue(null) is not IList providers)
            return;

        var providerType = genericProviderType.MakeGenericType(typeof(CqcBuildProfileDefinesSettings));
        if (providers.Cast<object>().Any(provider => provider.GetType() == providerType))
            return;

        var provider = Activator.CreateInstance(providerType,
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            null, new object[] { createProvider() }, null);
        providers.Add(provider);
    }
}

[InitializeOnLoad, NoAutoStaticsCleanup] // Static ctor is incompatible with AutoStaticsCleanup; no static state.
internal static partial class CqcBuildProfileDefinesMenuInjector
{
    static CqcBuildProfileDefinesMenuInjector()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        EditorApplication.delayCall += CqcBuildProfileDefinesSettings.AddToInternalProviderCache;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange _)
    {
        EditorApplication.delayCall += CqcBuildProfileDefinesSettings.AddToInternalProviderCache;
    }
}

[CustomEditor(typeof(CqcBuildProfileDefinesSettings))]
[AutoStaticsCleanup]
internal sealed partial class CqcBuildProfileDefinesSettingsEditor : Editor
{
    private const string DefinePrefix = "CQC_";
    private static readonly Regex DefinePattern = new(@"\bCQC_[A-Za-z0-9_]+\b", RegexOptions.Compiled);
    private static readonly string[] SearchRoots = { "Assets", "Packages", "ProjectSettings" };
    private static readonly string[] SearchExtensions = { ".cs", ".asmdef", ".shader", ".hlsl", ".cginc", ".compute" };

    private static List<string> s_ProjectDefines;

    public override VisualElement CreateInspectorGUI()
    {
        return new IMGUIContainer(DrawInspectorGui);
    }

    private void DrawInspectorGui()
    {
        var profile = GetContainingBuildProfile(target);
        if (profile == null)
        {
            EditorGUILayout.HelpBox("CQC Defines must be attached to a Build Profile.", MessageType.Error);
            return;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("CQC Scripting Defines", EditorStyles.boldLabel);
            if (GUILayout.Button("Refresh", GUILayout.Width(80)))
                s_ProjectDefines = null;
        }

        EditorGUILayout.HelpBox(
            "CQC_ symbols are discovered automatically from project source files. Changes are saved to this Build Profile.",
            MessageType.None);

        var availableDefines = GetProjectDefines(profile);
        if (availableDefines.Count == 0)
            EditorGUILayout.HelpBox("No CQC_ symbols were found in the project.", MessageType.Info);

        var enabledDefines = new HashSet<string>(profile.scriptingDefines ?? Array.Empty<string>(), StringComparer.Ordinal);
        foreach (var define in availableDefines)
            DrawDefineToggle(profile, enabledDefines, define);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("External Debug", EditorStyles.boldLabel);
        DrawDefineToggle(profile, enabledDefines, CqcProjectSettings.ExternalDebugSymbol,
            CqcProjectSettings.instance.CustomSymbols.Contains(CqcProjectSettings.ExternalDebugSymbol));

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Custom Symbols", EditorStyles.boldLabel);
        foreach (var define in CqcProjectSettings.instance.CustomSymbols
                     .Where(define => !string.Equals(define, CqcProjectSettings.ExternalDebugSymbol, StringComparison.Ordinal)))
            DrawDefineToggle(profile, enabledDefines, define);
    }

    private static void DrawDefineToggle(BuildProfile profile, HashSet<string> enabledDefines, string define,
        bool visible = true)
    {
        if (!visible)
            return;

        var enabled = enabledDefines.Contains(define);
        var newEnabled = EditorGUILayout.ToggleLeft(define, enabled);
        if (newEnabled == enabled)
            return;

        Undo.RecordObject(profile, "Toggle Build Profile Define");
        if (newEnabled)
            enabledDefines.Add(define);
        else
            enabledDefines.Remove(define);

        profile.scriptingDefines = enabledDefines.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssetIfDirty(profile);
    }

    private static BuildProfile GetContainingBuildProfile(UnityEngine.Object settings)
    {
        var path = AssetDatabase.GetAssetPath(settings);
        return AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(BuildProfile)
            ? AssetDatabase.LoadAssetAtPath<BuildProfile>(path)
            : null;
    }

    private static List<string> GetProjectDefines(BuildProfile profile)
    {
        if (s_ProjectDefines == null)
        {
            s_ProjectDefines = new HashSet<string>(
                EnumerateDefinesInProject(), StringComparer.Ordinal).OrderBy(value => value, StringComparer.Ordinal).ToList();
        }

        // Keeps profile defines visible even when they no longer appear in a source file.
        return s_ProjectDefines
            .Concat(profile.scriptingDefines ?? Array.Empty<string>())
            .Where(define => define.StartsWith(DefinePrefix, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(define => define, StringComparer.Ordinal)
            .ToList();
    }

    private static IEnumerable<string> EnumerateDefinesInProject()
    {
        foreach (var root in SearchRoots.Where(Directory.Exists))
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                    .Where(path => SearchExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase));
            }
            catch (IOException)
            {
                continue;
            }

            foreach (var file in files)
            {
                string text;
                try
                {
                    text = File.ReadAllText(file);
                }
                catch (IOException)
                {
                    continue;
                }

                foreach (Match match in DefinePattern.Matches(text))
                    yield return match.Value;
            }
        }
    }
}
