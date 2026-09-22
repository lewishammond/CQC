using System;
using System.Collections.Generic;
using System.Linq;
using CQC.Game.Player.Names;
using UnityEditor;
using UnityEngine;

namespace Game.Player.Names.Editor
{
    [CustomEditor(typeof(DefaultNamesRegistry))]
    public sealed class DefaultNamesRegistryEditor : UnityEditor.Editor
    {
        private readonly List<string> names = new();

        private string search = "";
        private string newName = "";
        private Vector2 scroll;

        private const float CellWidth = 90f;
        private const float CellHeight = 24f;

        private GUIStyle nameStyle;
        private GUIStyle invalidStyle;

        private void OnEnable()
        {
            Reload();
        }

        private void Reload()
        {
            names.Clear();

            var registry = (DefaultNamesRegistry)target;

            for (int i = 0; i < registry.Count; i++)
                names.Add(registry.GetName(i));
        }

        public override void OnInspectorGUI()
        {
            var registry = (DefaultNamesRegistry)target;

            InitializeStyles();

            DrawHeader();
            EditorGUILayout.Space(4);

            DrawToolbar(registry);
            EditorGUILayout.Space(6);

            DrawGrid(registry);

            EditorGUILayout.Space(6);
            DrawAddBar(registry);
        }

        // ─────────────────────────────────────────────────────────
        // Header
        // ─────────────────────────────────────────────────────────

        private void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    "Default Names",
                    EditorStyles.boldLabel);

                GUILayout.FlexibleSpace();

                GUILayout.Label(
                    $"{names.Count} names  •  {names.Count * 3} bytes",
                    EditorStyles.miniLabel);
            }
        }

        // ─────────────────────────────────────────────────────────
        // Toolbar
        // ─────────────────────────────────────────────────────────

        private void DrawToolbar(DefaultNamesRegistry registry)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                search = EditorGUILayout.TextField(
                    search,
                    EditorStyles.toolbarSearchField);

                if (GUILayout.Button(
                        "Sort A-Z",
                        EditorStyles.miniButton,
                        GUILayout.Width(70)))
                {
                    Undo.RecordObject(registry, "Sort Names");

                    names.Sort(StringComparer.Ordinal);

                    Save(registry);
                }
            }
        }

        // ─────────────────────────────────────────────────────────
        // Grid
        // ─────────────────────────────────────────────────────────

        private void DrawGrid(DefaultNamesRegistry registry)
        {
            float availableWidth = EditorGUIUtility.currentViewWidth - 35f;

            int columns = Mathf.Max(
                1,
                Mathf.FloorToInt(availableWidth / CellWidth));

            var visible = Enumerable.Range(0, names.Count)
                .Where(i =>
                    string.IsNullOrEmpty(search) ||
                    names[i].Contains(
                        search,
                        StringComparison.OrdinalIgnoreCase))
                .ToArray();

            if (visible.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "No matching names.",
                    MessageType.Info);

                return;
            }

            int removeIndex = -1;

            scroll = EditorGUILayout.BeginScrollView(
                scroll,
                GUILayout.MaxHeight(400));

            for (int row = 0; row < visible.Length; row += columns)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int col = 0; col < columns; col++)
                    {
                        int visibleIndex = row + col;

                        if (visibleIndex >= visible.Length)
                            break;

                        int index = visible[visibleIndex];

                        if (DrawNameCell(index))
                            removeIndex = index;
                    }

                    GUILayout.FlexibleSpace();
                }
            }

            EditorGUILayout.EndScrollView();

            if (removeIndex >= 0)
            {
                Undo.RecordObject(registry, "Remove Name");

                names.RemoveAt(removeIndex);

                Save(registry);
            }
        }

        private bool DrawNameCell(int index)
        {
            string current = names[index];

            bool duplicate =
                names.Count(x =>
                    string.Equals(
                        x,
                        current,
                        StringComparison.OrdinalIgnoreCase)) > 1;

            using (new EditorGUILayout.HorizontalScope(
                       GUILayout.Width(CellWidth - 4),
                       GUILayout.Height(CellHeight)))
            {
                EditorGUI.BeginChangeCheck();

                string edited = EditorGUILayout.TextField(
                    current,
                    duplicate ? invalidStyle : nameStyle,
                    GUILayout.Width(58));

                if (EditorGUI.EndChangeCheck())
                {
                    edited = Sanitize(edited);

                    if (edited.Length == 3)
                    {
                        var registry =
                            (DefaultNamesRegistry)target;

                        Undo.RecordObject(
                            registry,
                            "Edit Name");

                        names[index] = edited;

                        Save(registry);
                    }
                }

                if (GUILayout.Button(
                        "×",
                        EditorStyles.miniButton,
                        GUILayout.Width(20),
                        GUILayout.Height(18)))
                {
                    return true;
                }
            }

            return false;
        }

        // ─────────────────────────────────────────────────────────
        // Add
        // ─────────────────────────────────────────────────────────

        private void DrawAddBar(DefaultNamesRegistry registry)
        {
            EditorGUILayout.LabelField(
                "Add Name",
                EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.SetNextControlName("NewName");

                newName = EditorGUILayout.TextField(
                    Sanitize(newName));

                bool valid =
                    newName.Length == 3 &&
                    !names.Contains(
                        newName,
                        StringComparer.OrdinalIgnoreCase);

                using (new EditorGUI.DisabledScope(!valid))
                {
                    if (GUILayout.Button(
                            "Add",
                            GUILayout.Width(60)))
                    {
                        Undo.RecordObject(
                            registry,
                            "Add Name");

                        names.Add(newName);
                        newName = "";

                        Save(registry);

                        GUI.FocusControl("NewName");
                    }
                }
            }

            if (newName.Length > 0)
            {
                if (newName.Length != 3)
                {
                    EditorGUILayout.HelpBox(
                        "Names must contain exactly 3 letters.",
                        MessageType.Warning);
                }
                else if (names.Contains(
                             newName,
                             StringComparer.OrdinalIgnoreCase))
                {
                    EditorGUILayout.HelpBox(
                        $"{newName} already exists.",
                        MessageType.Warning);
                }
            }
        }

        // ─────────────────────────────────────────────────────────
        // Serialization
        // ─────────────────────────────────────────────────────────

        private void Save(DefaultNamesRegistry registry)
        {
            registry.EditorSetNames(names.ToArray());

            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssetIfDirty(registry);
        }

        private static string Sanitize(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";

            Span<char> buffer = stackalloc char[3];

            int count = 0;

            foreach (char c in value.ToUpperInvariant())
            {
                if (count == 3)
                    break;

                if (c is >= 'A' and <= 'Z')
                    buffer[count++] = c;
            }

            return new string(buffer[..count]);
        }

        // ─────────────────────────────────────────────────────────
        // Styles
        // ─────────────────────────────────────────────────────────

        private void InitializeStyles()
        {
            if (nameStyle != null)
                return;

            nameStyle = new GUIStyle(EditorStyles.textField)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold
            };

            invalidStyle = new GUIStyle(nameStyle);

            invalidStyle.normal.textColor =
                new Color(1f, 0.45f, 0.35f);
        }
    }
}