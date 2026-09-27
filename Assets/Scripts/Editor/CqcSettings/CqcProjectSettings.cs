using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal sealed class CqcProjectSettings : ScriptableSingleton<CqcProjectSettings>
{
    internal const string ExternalDebugSymbol = "EXT_DEBUG_ENABLE";
    internal const string LevelMenuDebugSymbol = "CQC_DEBUG_ALLOW_LVL_MENU";
    internal const string SplitScreenDebugSymbol = "CQC_DEBUG_ALLOW_SPLITCAM_DEBUG";
    internal const string PlayerReadyDebugSymbol = "CQC_DEBUG_PLAYER_READY";

    [SerializeField] private List<string> customSymbols = new()
    {
        ExternalDebugSymbol,
        LevelMenuDebugSymbol,
        SplitScreenDebugSymbol,
        PlayerReadyDebugSymbol
    };

    internal IEnumerable<string> CustomSymbols => customSymbols.Where(IsValidSymbol);

    internal void SaveSettings()
    {
        Save(true);
    }

    [SettingsProvider]
    private static SettingsProvider CreateSettingsProvider()
    {
        return new SettingsProvider("Project/CQC Settings", SettingsScope.Project)
        {
            label = "CQC Settings",
            guiHandler = _ => DrawSettingsGui(),
            keywords = new HashSet<string>(new[] { "CQC", "scripting", "defines", "symbols" })
        };
    }

    private static void DrawSettingsGui()
    {
        var settings = instance;
        EditorGUILayout.LabelField("Build Profile Symbols", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Symbols listed here are available in the CQC Scripting Defines Build Profile setting. " +
            "Enable them per profile from the Build Profile Settings window.",
            MessageType.None);

        for (var i = 0; i < settings.customSymbols.Count; i++)
            using (new EditorGUILayout.HorizontalScope())
            {
                var symbol = EditorGUILayout.TextField(settings.customSymbols[i]);
                if (GUILayout.Button("Remove", GUILayout.Width(70)))
                {
                    settings.customSymbols.RemoveAt(i);
                    settings.SaveSettings();
                    GUIUtility.ExitGUI();
                }

                var sanitized = SanitizeSymbol(symbol);
                if (sanitized != settings.customSymbols[i])
                {
                    settings.customSymbols[i] = sanitized;
                    settings.SaveSettings();
                }
            }

        if (GUILayout.Button("Add Symbol"))
        {
            settings.customSymbols.Add("NEW_SYMBOL");
            settings.SaveSettings();
        }
    }

    private static string SanitizeSymbol(string symbol)
    {
        return new string((symbol ?? string.Empty)
            .Where(character => char.IsLetterOrDigit(character) || character == '_')
            .ToArray());
    }

    private static bool IsValidSymbol(string symbol)
    {
        return !string.IsNullOrEmpty(symbol) &&
               (char.IsLetter(symbol[0]) || symbol[0] == '_') &&
               symbol.All(character => char.IsLetterOrDigit(character) || character == '_');
    }
}