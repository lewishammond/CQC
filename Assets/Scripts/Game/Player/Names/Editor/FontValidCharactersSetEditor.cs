using CQC.Game.Player.Names;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.Player.Names.Editor
{
    [CustomEditor(typeof(FontValidCharactersSet))]
    public sealed class FontValidCharactersSetEditor : UnityEditor.Editor
    {
        private const float CellSize = 34f;

        private string search = "";
        private Vector2 scroll;
        private GUIStyle cellStyle;

        public override void OnInspectorGUI()
        {
            var set = (FontValidCharactersSet)target;

            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("fonts"), true);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("mode"));
            bool fontChanged = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();

            if (fontChanged)
                Scan(set);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!HasFont(set)))
                {
                    if (GUILayout.Button("Scan Font"))
                        Scan(set);
                }

                GUILayout.FlexibleSpace();
                GUILayout.Label($"{set.Count} characters", EditorStyles.miniLabel);
            }

            if (!HasFont(set))
            {
                EditorGUILayout.HelpBox("Assign at least one font asset to list its valid name letters.", MessageType.Info);
                return;
            }

            EditorGUILayout.Space(4);
            search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);

            DrawGrid(set);
        }

        private static bool HasFont(FontValidCharactersSet set)
        {
            foreach (var f in set.Fonts)
            {
                if (f != null)
                    return true;
            }

            return false;
        }

        private void DrawGrid(FontValidCharactersSet set)
        {
            InitializeStyles();

            string filter = search?.ToUpperInvariant() ?? "";
            int columns = Mathf.Max(1, Mathf.FloorToInt((EditorGUIUtility.currentViewWidth - 35f) / CellSize));
            int shown = 0;

            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MaxHeight(400));

            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < set.Count; i++)
            {
                char c = set[i];

                if (filter.Length > 0 && filter.IndexOf(c) < 0)
                    continue;

                if (shown > 0 && shown % columns == 0)
                {
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                }

                if (GUILayout.Button(
                        new GUIContent(c.ToString(), $"U+{(int)c:X4} - click to copy"),
                        cellStyle,
                        GUILayout.Width(CellSize - 4),
                        GUILayout.Height(CellSize - 4)))
                {
                    EditorGUIUtility.systemCopyBuffer = c.ToString();
                    ShowNotification(c);
                }

                shown++;
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndScrollView();

            if (shown == 0)
                EditorGUILayout.HelpBox("No matching characters.", MessageType.Info);
        }

        private static void ShowNotification(char c)
        {
            if (EditorWindow.focusedWindow != null)
                EditorWindow.focusedWindow.ShowNotification(new GUIContent($"Copied '{c}'"), 0.75);
        }

        private void Scan(FontValidCharactersSet set)
        {
            Undo.RecordObject(set, "Scan Font Characters");
            set.EditorScanFont();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);
        }

        private void InitializeStyles()
        {
            if (cellStyle != null)
                return;

            cellStyle = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
        }
    }
}
