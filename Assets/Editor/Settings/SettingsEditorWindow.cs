using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CQC.Settings;
using UnityEditor;
using UnityEngine;

namespace CQC.Settings.Editor
{
    public sealed class SettingsEditorWindow : EditorWindow
    {
        private readonly List<Type> settingTypes = new List<Type>();
        private readonly string[] platforms = { "", "Windows", "SteamDeck" };
        private int selectedType;
        private int selectedPlatform;
        private object values;
        private Vector2 scroll;
        private string status;

        [MenuItem("CQC/Settings Editor")]
        public static void Open() => GetWindow<SettingsEditorWindow>("CQC Settings");

        private void OnEnable()
        {
            settingTypes.Clear();
            settingTypes.AddRange(AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(GetLoadableTypes)
                .Where(type => type.IsClass && !type.IsAbstract && type.GetCustomAttribute<SettingsDefinitionAttribute>() != null)
                .OrderBy(type => type.FullName));
            LoadSelected();
        }

        private void OnGUI()
        {
            if (settingTypes.Count == 0)
            {
                EditorGUILayout.HelpBox("Add [SettingsDefinition] to a public C# settings class to edit it here.", MessageType.Info);
                return;
            }

            EditorGUI.BeginChangeCheck();
            selectedType = EditorGUILayout.Popup("Settings Type", selectedType, settingTypes.Select(type => type.FullName).ToArray());
            selectedPlatform = EditorGUILayout.Popup("Platform", selectedPlatform, platforms.Select(platform => string.IsNullOrEmpty(platform) ? "Default" : platform).ToArray());
            if (EditorGUI.EndChangeCheck())
            {
                LoadSelected();
            }

            if (values == null)
            {
                return;
            }

            EditorGUI.BeginChangeCheck();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawObject(values, settingTypes[selectedType].Name);
            EditorGUILayout.EndScrollView();
            if (EditorGUI.EndChangeCheck())
            {
                ApplyToCurrentSettings();
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Save Default XML"))
            {
                SaveSelected();
            }

            if (!string.IsNullOrEmpty(status))
            {
                EditorGUILayout.HelpBox(status, MessageType.Info);
            }
        }

        private void LoadSelected()
        {
            if (settingTypes.Count == 0) return;
            var type = settingTypes[Mathf.Clamp(selectedType, 0, settingTypes.Count - 1)];
            values = Activator.CreateInstance(type);
            string path = SettingsPlatformFileNames.GetFileName("Assets/Settings", platforms[selectedPlatform]);
            if (System.IO.File.Exists(path))
            {
                try
                {
                    var method = typeof(SettingsSerializer).GetMethod(nameof(SettingsSerializer.Deserialize)).MakeGenericMethod(type);
                    values = method.Invoke(null, new[] { System.IO.File.ReadAllText(path), values, (object)type.GetCustomAttribute<SettingsDefinitionAttribute>().Version });
                }
                catch (Exception exception)
                {
                    status = exception.InnerException?.Message ?? exception.Message;
                }
            }
            ApplyToCurrentSettings();
            Repaint();
        }

        private void ApplyToCurrentSettings()
        {
            var method = typeof(SettingsEditorWindow).GetMethod(nameof(ApplyGeneric), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(values.GetType());
            method.Invoke(null, new[] { values });
            status = "Unsaved changes applied to current settings.";
        }

        private static void ApplyGeneric<T>(T current)
        {
            SettingsServiceRegistry.Apply(current);
        }

        private void SaveSelected()
        {
            string path = SettingsPlatformFileNames.GetFileName("Assets/Settings", platforms[selectedPlatform]);
            string xml = typeof(SettingsSerializer).GetMethod(nameof(SettingsSerializer.Serialize)).MakeGenericMethod(values.GetType())
                .Invoke(null, new[] { values, (object)values.GetType().GetCustomAttribute<SettingsDefinitionAttribute>().Version }) as string;
            System.IO.Directory.CreateDirectory("Assets/Settings");
            System.IO.File.WriteAllText(path, xml);
            AssetDatabase.Refresh();
            status = "Saved " + path;
        }

        private static void DrawObject(object target, string label)
        {
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
            foreach (var field in target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                if (field.IsNotSerialized) continue;
                object value = field.GetValue(target);
                object edited = DrawValue(ObjectNames.NicifyVariableName(field.Name), field.FieldType, value);
                if (edited != null || field.FieldType.IsValueType) field.SetValue(target, edited);
            }
        }

        private static object DrawValue(string label, Type type, object value)
        {
            if (type == typeof(string)) return EditorGUILayout.TextField(label, (string)value ?? string.Empty);
            if (type == typeof(int)) return EditorGUILayout.IntField(label, value == null ? 0 : (int)value);
            if (type == typeof(float)) return EditorGUILayout.FloatField(label, value == null ? 0 : (float)value);
            if (type == typeof(double)) return EditorGUILayout.DoubleField(label, value == null ? 0 : (double)value);
            if (type == typeof(bool)) return EditorGUILayout.Toggle(label, value != null && (bool)value);
            if (type == typeof(long)) return EditorGUILayout.LongField(label, value == null ? 0 : (long)value);
            if (type.IsEnum) return EditorGUILayout.EnumPopup(label, value == null ? (Enum)Enum.GetValues(type).GetValue(0) : (Enum)value);
            if (type == typeof(Vector2)) return EditorGUILayout.Vector2Field(label, value == null ? Vector2.zero : (Vector2)value);
            if (type == typeof(Vector3)) return EditorGUILayout.Vector3Field(label, value == null ? Vector3.zero : (Vector3)value);
            if (type == typeof(Color)) return EditorGUILayout.ColorField(label, value == null ? Color.white : (Color)value);

            if (value == null) value = Activator.CreateInstance(type);
            EditorGUILayout.BeginVertical("box");
            DrawObject(value, label);
            EditorGUILayout.EndVertical();
            return value;
        }

        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException exception) { return exception.Types.Where(type => type != null); }
        }
    }
}
