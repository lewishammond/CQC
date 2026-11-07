using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

namespace CQC.Settings.Editor
{
    /// <summary>
    /// CQC/Windows/Settings Editor. Left: menu categories. Middle: the settings in the selected category. Right: the
    /// selected setting's details and default value. Structural edits (add, move, reorder, delete, widget changes) are
    /// written back to the settings class with "Apply to Code"; value edits apply live and save with "Save Default XML".
    /// </summary>
    public sealed class SettingsEditorWindow : EditorWindow
    {
        private const string UiTable = "UI";

        private readonly List<Type> m_Types = new();
        private readonly string[] m_Platforms = { "", "Windows", "SteamDeck" };
        private readonly List<SettingSpec> m_Specs = new();
        private readonly Dictionary<string, string> m_NewLabels = new(); // key -> English, written on Apply
        private readonly HashSet<string> m_RemovedKeys = new();

        private int m_TypeIndex;
        private int m_Platform;
        private object m_Values;
        private string m_Category;
        private SettingSpec m_Selected;
        private bool m_CodeDirty;
        private bool m_StructureChanged;
        private string m_Status;
        private Vector2 m_CategoryScroll, m_ListScroll, m_DetailScroll;

        private SettingSpec m_Draft;
        private string m_DraftLabel = "";
        private string m_NewCategory = "";
        private string m_DraftOptions = "";

        private Type SelectedType => m_Types.Count == 0 ? null : m_Types[Mathf.Clamp(m_TypeIndex, 0, m_Types.Count - 1)];

        [MenuItem("CQC/Windows/Settings Editor", priority = -3)]
        public static void Open() => GetWindow<SettingsEditorWindow>("CQC Settings");

        private void OnEnable()
        {
            m_Types.Clear();
            m_Types.AddRange(TypeCache.GetTypesWithAttribute<SettingsDefinitionAttribute>()
                .Where(t => t.IsClass && !t.IsAbstract).OrderBy(t => t.FullName));
            Reload();
        }

        // ---------------------------------------------------------------- Loading

        private void Reload()
        {
            m_Specs.Clear();
            m_NewLabels.Clear();
            m_RemovedKeys.Clear();
            m_CodeDirty = m_StructureChanged = false;
            m_Selected = null;
            m_Draft = null;
            var type = SelectedType;
            if (type == null)
                return;
            var defaults = Activator.CreateInstance(type);
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
                if (!field.IsNotSerialized)
                    m_Specs.Add(SettingSpec.From(field, defaults));
            if (m_Category == null || Categories().All(c => c.key != m_Category))
                m_Category = Categories().Select(c => c.key).FirstOrDefault();
            LoadValues();
        }

        private void LoadValues()
        {
            var type = SelectedType;
            m_Values = Activator.CreateInstance(type);
            string path = SettingsPlatformFileNames.GetFileName("Assets/Settings", m_Platforms[m_Platform]);
            if (System.IO.File.Exists(path)) {
                try {
                    var method = typeof(SettingsSerializer).GetMethod(nameof(SettingsSerializer.Deserialize)).MakeGenericMethod(type);
                    m_Values = method.Invoke(null, new[] { System.IO.File.ReadAllText(path), m_Values, (object)Version(type) });
                } catch (Exception exception) {
                    m_Status = exception.InnerException?.Message ?? exception.Message;
                }
            }
            ApplyLive();
        }

        private static int Version(Type type) => type.GetCustomAttribute<SettingsDefinitionAttribute>()?.Version ?? 1;

        private List<(string key, int order)> Categories() =>
            m_Specs.GroupBy(s => s.CategoryKey).Select(g => (g.Key, g.Min(s => s.CategoryOrder))).OrderBy(c => c.Item2).ToList();

        // ---------------------------------------------------------------- GUI

        private void OnGUI()
        {
            if (SelectedType == null) {
                EditorGUILayout.HelpBox("Add [SettingsDefinition] to a public C# settings class to edit it here.", MessageType.Info);
                return;
            }

            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar)) {
                EditorGUI.BeginChangeCheck();
                m_TypeIndex = EditorGUILayout.Popup(m_TypeIndex, m_Types.Select(t => t.Name).ToArray(), EditorStyles.toolbarPopup, GUILayout.Width(180));
                if (EditorGUI.EndChangeCheck())
                    Reload();
                EditorGUI.BeginChangeCheck();
                m_Platform = EditorGUILayout.Popup(m_Platform, m_Platforms.Select(p => string.IsNullOrEmpty(p) ? "Default" : p).ToArray(), EditorStyles.toolbarPopup, GUILayout.Width(120));
                if (EditorGUI.EndChangeCheck())
                    LoadValues();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("+ Add Setting", EditorStyles.toolbarButton))
                    StartDraft();
            }

            using (new EditorGUILayout.HorizontalScope(GUILayout.ExpandHeight(true))) {
                DrawCategories();
                DrawSettingsList();
                DrawDetails();
            }

            using (new EditorGUILayout.HorizontalScope()) {
                using (new EditorGUI.DisabledScope(!m_CodeDirty)) {
                    var old = GUI.backgroundColor;
                    if (m_CodeDirty) GUI.backgroundColor = new Color(0.55f, 0.85f, 1f);
                    if (GUILayout.Button(m_CodeDirty ? "Apply to Code *" : "Apply to Code", GUILayout.Height(26)))
                        ApplyToCode();
                    GUI.backgroundColor = old;
                    if (GUILayout.Button("Revert", GUILayout.Height(26), GUILayout.Width(80)))
                        Reload();
                }
                if (GUILayout.Button("Save Default XML", GUILayout.Height(26)))
                    SaveXml();
            }
            if (!string.IsNullOrEmpty(m_Status))
                EditorGUILayout.HelpBox(m_Status, MessageType.Info);
        }

        private void DrawCategories()
        {
            using var _ = new EditorGUILayout.VerticalScope("box", GUILayout.Width(220), GUILayout.ExpandHeight(true));
            GUILayout.Label("Categories", EditorStyles.boldLabel);
            m_CategoryScroll = EditorGUILayout.BeginScrollView(m_CategoryScroll);
            var categories = Categories();
            for (int i = 0; i < categories.Count; i++) {
                var (key, _) = categories[i];
                using (new EditorGUILayout.HorizontalScope()) {
                    bool selected = key == m_Category;
                    if (GUILayout.Toggle(selected, Label(key), "Button") && !selected) {
                        m_Category = key;
                        m_Selected = null;
                    }
                    using (new EditorGUI.DisabledScope(i == 0))
                        if (GUILayout.Button("▲", GUILayout.Width(22))) SwapCategories(categories, i, i - 1);
                    using (new EditorGUI.DisabledScope(i == categories.Count - 1))
                        if (GUILayout.Button("▼", GUILayout.Width(22))) SwapCategories(categories, i, i + 1);
                }
                // Drop target: drag a setting here to move it.
                HandleDrop(GUILayoutUtility.GetLastRect(), key);
            }
            EditorGUILayout.EndScrollView();

            GUILayout.Label("New category", EditorStyles.miniBoldLabel);
            m_NewCategory = EditorGUILayout.TextField(m_NewCategory);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(m_NewCategory)))
                if (GUILayout.Button("Add Category")) {
                    string key = "Settings.Category." + Identifier(m_NewCategory);
                    m_NewLabels[key] = m_NewCategory.Trim();
                    m_Category = key;
                    m_NewCategory = "";
                    StartDraft();
                    m_Status = "A category appears once it has a setting. Fill in the new setting on the right.";
                }
        }

        private void DrawSettingsList()
        {
            using var _ = new EditorGUILayout.VerticalScope("box", GUILayout.Width(300), GUILayout.ExpandHeight(true));
            GUILayout.Label(m_Category != null ? Label(m_Category) : "Settings", EditorStyles.boldLabel);
            m_ListScroll = EditorGUILayout.BeginScrollView(m_ListScroll);
            var items = m_Specs.Where(s => s.CategoryKey == m_Category).OrderBy(s => s.Order).ToList();
            for (int i = 0; i < items.Count; i++) {
                var spec = items[i];
                using (new EditorGUILayout.HorizontalScope()) {
                    string label = ObjectNames.NicifyVariableName(spec.Name) + (spec.ShownInMenu ? "" : "  (hidden)")
                        + (ShownOnPreviewPlatform(spec) ? "" : "  (not on " + PlatformName() + ")");
                    if (GUILayout.Toggle(m_Selected == spec, label, "Button")) {
                        if (m_Selected != spec) {
                            m_Selected = spec;
                            m_Draft = null;
                            GUI.FocusControl(null);
                        }
                    }
                    StartDrag(GUILayoutUtility.GetLastRect(), spec);
                    using (new EditorGUI.DisabledScope(i == 0))
                        if (GUILayout.Button("▲", GUILayout.Width(22))) SwapOrder(items, i, i - 1);
                    using (new EditorGUI.DisabledScope(i == items.Count - 1))
                        if (GUILayout.Button("▼", GUILayout.Width(22))) SwapOrder(items, i, i + 1);
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("Drag a setting onto a category to move it.", MessageType.None);
        }

        private void DrawDetails()
        {
            using var _ = new EditorGUILayout.VerticalScope("box", GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            m_DetailScroll = EditorGUILayout.BeginScrollView(m_DetailScroll);
            if (m_Draft != null)
                DrawDraft();
            else if (m_Selected != null)
                DrawSelected();
            else
                EditorGUILayout.HelpBox("Pick a setting, or press + Add Setting.", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        private void DrawSelected()
        {
            var spec = m_Selected;
            GUILayout.Label(ObjectNames.NicifyVariableName(spec.Name), EditorStyles.largeLabel);
            EditorGUILayout.LabelField("Field", $"{spec.TypeName} {spec.Name}");

            // Value: live-applied, saved with Save Default XML.
            var field = SelectedType.GetField(spec.Name);
            if (field != null && m_Values != null) {
                EditorGUI.BeginChangeCheck();
                var edited = DrawValue("Value (" + PlatformName() + ")", field.FieldType, field.GetValue(m_Values), spec);
                if (EditorGUI.EndChangeCheck()) {
                    field.SetValue(m_Values, edited);
                    ApplyLive();
                }
            } else {
                EditorGUILayout.HelpBox("Apply to Code to edit this setting's value.", MessageType.None);
            }

            EditorGUILayout.Space();
            GUILayout.Label("Menu", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            DrawSpecFields(spec, isDraft: false);
            if (EditorGUI.EndChangeCheck())
                m_CodeDirty = true;

            EditorGUILayout.Space();
            GUILayout.Label("Apply it in game", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel($"GameSettingsHub.Subscribe(s => /* use */ s.{spec.Name});", EditorStyles.textField, GUILayout.Height(18));
            EditorGUILayout.HelpBox("Write the apply code in the system that owns this value (e.g. AudioVolumes). Unsubscribe when it goes away.", MessageType.None);

            EditorGUILayout.Space();
            if (GUILayout.Button("Delete Setting") &&
                EditorUtility.DisplayDialog("Delete setting", $"Remove '{spec.Name}' from {SelectedType.Name} and its label from the UI table?", "Delete", "Cancel")) {
                m_Specs.Remove(spec);
                if (!string.IsNullOrEmpty(spec.LabelKey))
                    m_RemovedKeys.Add(spec.LabelKey);
                m_Selected = null;
                m_CodeDirty = m_StructureChanged = true;
            }
        }

        private void DrawDraft()
        {
            GUILayout.Label("New Setting", EditorStyles.largeLabel);
            m_Draft.Name = Identifier(EditorGUILayout.TextField("Name", m_Draft.Name));
            m_DraftLabel = EditorGUILayout.TextField("Label (English)", m_DraftLabel);
            int typeIndex = Array.IndexOf(new[] { "float", "int", "bool" }, m_Draft.TypeName);
            typeIndex = EditorGUILayout.Popup("Type", Mathf.Max(0, typeIndex), new[] { "float", "int", "bool" });
            m_Draft.TypeName = new[] { "float", "int", "bool" }[typeIndex];
            if (m_Draft.TypeName == "bool") m_Draft.Kind = SettingKind.Toggle;
            else if (m_Draft.Kind == SettingKind.Toggle) m_Draft.Kind = SettingKind.Slider;
            if (m_Draft.TypeName == "float" && m_Draft.Kind == SettingKind.Choice) m_Draft.Kind = SettingKind.Slider;

            DrawSpecFields(m_Draft, isDraft: true);
            m_Draft.DefaultLiteral = DraftDefault();

            string error = DraftError();
            if (error != null)
                EditorGUILayout.HelpBox(error, MessageType.Warning);
            using (new EditorGUILayout.HorizontalScope()) {
                using (new EditorGUI.DisabledScope(error != null))
                    if (GUILayout.Button("Add")) AddDraft();
                if (GUILayout.Button("Cancel")) m_Draft = null;
            }
        }

        private float m_DraftFloat;
        private int m_DraftInt;
        private bool m_DraftBool;

        private string DraftDefault()
        {
            switch (m_Draft.TypeName) {
                case "bool":
                    m_DraftBool = EditorGUILayout.Toggle("Default", m_DraftBool);
                    return m_DraftBool ? "true" : "false";
                case "int":
                    m_DraftInt = EditorGUILayout.IntField("Default", m_DraftInt);
                    return m_DraftInt.ToString();
                default:
                    m_DraftFloat = EditorGUILayout.FloatField("Default", m_DraftFloat);
                    return SettingSpec.Literal(m_DraftFloat, typeof(float));
            }
        }

        private void DrawSpecFields(SettingSpec spec, bool isDraft)
        {
            var categories = Categories().Select(c => c.key).ToList();
            if (m_Category != null && !categories.Contains(m_Category)) categories.Add(m_Category);
            int index = Mathf.Max(0, categories.IndexOf(spec.CategoryKey));
            index = EditorGUILayout.Popup("Category", index, categories.Select(Label).ToArray());
            if (categories.Count > 0 && categories[index] != spec.CategoryKey)
                MoveTo(spec, categories[index]);

            spec.ShownInMenu = EditorGUILayout.Toggle("Show in menu", spec.ShownInMenu);
            if (!spec.ShownInMenu)
                return;
            if (!isDraft)
                spec.LabelKey = EditorGUILayout.TextField("Label key", spec.LabelKey);
            if (spec.TypeName != "bool" && spec.TypeName != "float")
                spec.Kind = (SettingKind)EditorGUILayout.EnumPopup("Widget", spec.Kind);
            switch (spec.Kind) {
                case SettingKind.Slider:
                    spec.Min = EditorGUILayout.FloatField("Min", spec.Min);
                    spec.Max = EditorGUILayout.FloatField("Max", spec.Max);
                    spec.Step = EditorGUILayout.FloatField("Step", spec.Step);
                    spec.Percent = EditorGUILayout.Toggle("Show as %", spec.Percent);
                    spec.MaxLabelKey = EditorGUILayout.TextField(new GUIContent("Max label key", "Optional UI table key shown at Max (e.g. Settings.Uncapped)."), spec.MaxLabelKey);
                    break;
                case SettingKind.DynamicChoice:
                    spec.ProviderId = EditorGUILayout.TextField(new GUIContent("Options provider", "Id the owning system registers with SettingOptionProviders.Register."), spec.ProviderId);
                    break;
                case SettingKind.Action:
                    spec.ActionId = EditorGUILayout.TextField(new GUIContent("Action id", "Which screen the menu opens (e.g. rebind.Gamepad)."), spec.ActionId);
                    break;
                case SettingKind.Choice:
                    if (isDraft) {
                        m_DraftOptions = EditorGUILayout.TextField(new GUIContent("Options (English)", "Comma separated; each becomes a UI table entry."), m_DraftOptions);
                    } else {
                        EditorGUILayout.LabelField("Options", string.Join(", ", spec.OptionKeys));
                    }
                    break;
            }
            spec.RequiresConfirm = EditorGUILayout.Toggle(new GUIContent("Ask to keep", "Keep / revert countdown after a change (display settings)."), spec.RequiresConfirm);
            spec.Platforms = (SettingPlatform)EditorGUILayout.EnumFlagsField(
                new GUIContent("Platforms", "Show this setting in the menu only on these platforms. The value is saved everywhere."), spec.Platforms);
            spec.Tooltip = EditorGUILayout.TextField("Code comment", spec.Tooltip);
        }

        /// <summary>Whether the menu shows <paramref name="spec"/> on the platform picked in the toolbar (Default = everywhere).</summary>
        private bool ShownOnPreviewPlatform(SettingSpec spec) =>
            !Enum.TryParse(m_Platforms[m_Platform], out SettingPlatform platform) || (spec.Platforms & platform) != 0;

        // ---------------------------------------------------------------- Edits

        private void StartDraft()
        {
            m_Selected = null;
            m_DraftLabel = "";
            m_DraftOptions = "";
            m_DraftFloat = 1f;
            m_DraftInt = 0;
            m_DraftBool = false;
            var categoryOrder = Categories().Where(c => c.key == m_Category).Select(c => c.order).DefaultIfEmpty(Categories().Count).First();
            m_Draft = new SettingSpec {
                CategoryKey = m_Category ?? SettingsSchema.UncategorisedKey,
                CategoryOrder = categoryOrder,
                Order = m_Specs.Where(s => s.CategoryKey == m_Category).Select(s => s.Order + 1).DefaultIfEmpty(0).Max(),
            };
        }

        private string DraftError()
        {
            if (string.IsNullOrEmpty(m_Draft.Name)) return "Give it a name.";
            if (m_Specs.Any(s => s.Name == m_Draft.Name)) return "A setting with that name already exists.";
            if (m_Draft.ShownInMenu && string.IsNullOrWhiteSpace(m_DraftLabel)) return "Give it an English label for the menu.";
            if (m_Draft.Kind == SettingKind.Slider && m_Draft.Max <= m_Draft.Min) return "Max must be above Min.";
            if (m_Draft.Kind == SettingKind.Choice && Options().Length < 2) return "List at least two options.";
            return null;
        }

        private string[] Options() => m_DraftOptions.Split(',').Select(o => o.Trim()).Where(o => o.Length > 0).ToArray();

        private void AddDraft()
        {
            var spec = m_Draft;
            spec.LabelKey = "Settings." + spec.Name;
            m_NewLabels[spec.LabelKey] = m_DraftLabel.Trim();
            if (spec.Kind == SettingKind.Choice) {
                var options = Options();
                spec.OptionKeys = options.Select(o => $"Settings.{spec.Name}.{Identifier(o)}").ToArray();
                for (int i = 0; i < options.Length; i++)
                    m_NewLabels[spec.OptionKeys[i]] = options[i];
            }
            m_Specs.Add(spec);
            m_Draft = null;
            m_Selected = spec;
            m_Category = spec.CategoryKey;
            m_CodeDirty = m_StructureChanged = true;
            m_Status = $"Added {spec.Name}. Press Apply to Code to write it.";
        }

        private void MoveTo(SettingSpec spec, string category)
        {
            spec.CategoryKey = category;
            spec.CategoryOrder = Categories().Where(c => c.key == category && m_Specs.Any(s => s != spec && s.CategoryKey == category))
                .Select(c => c.order).DefaultIfEmpty(Categories().Count).First();
            spec.Order = m_Specs.Where(s => s != spec && s.CategoryKey == category).Select(s => s.Order + 1).DefaultIfEmpty(0).Max();
            m_CodeDirty = true;
        }

        private void SwapOrder(List<SettingSpec> items, int a, int b)
        {
            for (int i = 0; i < items.Count; i++) items[i].Order = i;
            (items[a].Order, items[b].Order) = (items[b].Order, items[a].Order);
            m_CodeDirty = true;
        }

        private void SwapCategories(List<(string key, int order)> categories, int a, int b)
        {
            var keys = categories.Select(c => c.key).ToList();
            (keys[a], keys[b]) = (keys[b], keys[a]);
            foreach (var spec in m_Specs)
                spec.CategoryOrder = keys.IndexOf(spec.CategoryKey);
            m_CodeDirty = true;
        }

        private void StartDrag(Rect rect, SettingSpec spec)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDrag && rect.Contains(e.mousePosition)) {
                DragAndDrop.PrepareStartDrag();
                DragAndDrop.SetGenericData("CQCSetting", spec);
                DragAndDrop.objectReferences = Array.Empty<UnityEngine.Object>();
                DragAndDrop.StartDrag(spec.Name);
                e.Use();
            }
        }

        private void HandleDrop(Rect rect, string category)
        {
            var e = Event.current;
            if ((e.type != EventType.DragUpdated && e.type != EventType.DragPerform) || !rect.Contains(e.mousePosition))
                return;
            if (DragAndDrop.GetGenericData("CQCSetting") is not SettingSpec spec)
                return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Move;
            if (e.type == EventType.DragPerform) {
                DragAndDrop.AcceptDrag();
                MoveTo(spec, category);
                m_Category = category;
            }
            e.Use();
        }

        // ---------------------------------------------------------------- Writing

        private void ApplyToCode()
        {
            try {
                WriteLabels();
                SettingsSourceWriter.Write(SelectedType, m_Specs, m_StructureChanged);
                m_Status = "Wrote " + SelectedType.Name + ". Unity is recompiling.";
                m_NewLabels.Clear();
                m_RemovedKeys.Clear();
                m_CodeDirty = m_StructureChanged = false;
            } catch (Exception exception) {
                m_Status = exception.Message;
            }
        }

        private void WriteLabels()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(UiTable);
            if (collection == null)
                throw new InvalidOperationException($"No '{UiTable}' String Table collection.");
            var table = (StringTable)collection.GetTable("en");
            foreach (var pair in m_NewLabels) {
                if (table.GetEntry(pair.Key) == null)
                    table.AddEntry(pair.Key, pair.Value);
                else
                    table.GetEntry(pair.Key).Value = pair.Value;
            }
            foreach (var key in m_RemovedKeys)
                if (m_Specs.All(s => s.LabelKey != key))
                    collection.RemoveEntry(key);
            EditorUtility.SetDirty(table);
            EditorUtility.SetDirty(collection.SharedData);
            AssetDatabase.SaveAssetIfDirty(table);
            AssetDatabase.SaveAssetIfDirty(collection.SharedData);
        }

        private void SaveXml()
        {
            string path = SettingsPlatformFileNames.GetFileName("Assets/Settings", m_Platforms[m_Platform]);
            string xml = typeof(SettingsSerializer).GetMethod(nameof(SettingsSerializer.Serialize)).MakeGenericMethod(m_Values.GetType())
                .Invoke(null, new[] { m_Values, (object)Version(m_Values.GetType()) }) as string;
            System.IO.Directory.CreateDirectory("Assets/Settings");
            System.IO.File.WriteAllText(path, xml);
            AssetDatabase.ImportAsset(path);
            m_Status = "Saved " + path;
        }

        private void ApplyLive()
        {
            typeof(SettingsEditorWindow).GetMethod(nameof(ApplyGeneric), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(m_Values.GetType()).Invoke(null, new[] { m_Values });
        }

        private static void ApplyGeneric<T>(T current) => SettingsServiceRegistry.Apply(current);

        // ---------------------------------------------------------------- Helpers

        private string PlatformName() => string.IsNullOrEmpty(m_Platforms[m_Platform]) ? "Default" : m_Platforms[m_Platform];

        /// <summary>English text for a table key (pending new labels first), else the key's last part.</summary>
        private string Label(string key)
        {
            if (m_NewLabels.TryGetValue(key, out var pending))
                return pending;
            var collection = LocalizationEditorSettings.GetStringTableCollection(UiTable);
            var entry = (collection?.GetTable("en") as StringTable)?.GetEntry(key);
            return entry != null && !string.IsNullOrEmpty(entry.Value) ? entry.Value : key.Substring(key.LastIndexOf('.') + 1);
        }

        private static string Identifier(string text)
        {
            var chars = (text ?? "").Where(char.IsLetterOrDigit).ToArray();
            string id = new string(chars);
            if (id.Length > 0 && char.IsDigit(id[0])) id = "_" + id;
            return id.Length > 0 ? char.ToUpperInvariant(id[0]) + id.Substring(1) : id;
        }

        private static object DrawValue(string label, Type type, object value, SettingSpec spec)
        {
            if (type == typeof(float))
                return spec.ShownInMenu && spec.Kind == SettingKind.Slider
                    ? EditorGUILayout.Slider(label, (float)value, spec.Min, spec.Max)
                    : EditorGUILayout.FloatField(label, (float)value);
            if (type == typeof(int)) return EditorGUILayout.IntField(label, (int)value);
            if (type == typeof(bool)) return EditorGUILayout.Toggle(label, (bool)value);
            if (type == typeof(string)) return EditorGUILayout.TextField(label, (string)value ?? "");
            if (type.IsEnum) return EditorGUILayout.EnumPopup(label, (Enum)value);
            EditorGUILayout.LabelField(label, value?.ToString() ?? "null");
            return value;
        }
    }
}
