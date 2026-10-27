using CQC.Game.Props;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Levels.Editor
{
    [CustomEditor(typeof(LevelRoot))]
    internal sealed class LevelRootEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if (GUILayout.Button("Open Level Editor", GUILayout.Height(26f)))
                LevelEditorWindow.Open();

            LevelValidationReport report = LevelEditorApi.Validate();
            foreach (LevelIssue issue in report.Issues)
            {
                MessageType type = issue.Severity switch
                {
                    LevelIssueSeverity.Error => MessageType.Error,
                    LevelIssueSeverity.Warning => MessageType.Warning,
                    _ => MessageType.Info,
                };
                EditorGUILayout.HelpBox(issue.Message, type);
            }

            EditorGUILayout.Space();
            DrawDefaultInspector();
        }
    }

    [CustomEditor(typeof(AsteroidField))]
    internal sealed class AsteroidFieldEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var field = (AsteroidField)target;
            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Bake", GUILayout.Height(24f)))
                    LevelEditorApi.BakeField(field);
                if (GUILayout.Button("New Layout", GUILayout.Height(24f)))
                {
                    Undo.RecordObject(field, "New Layout");
                    field.Seed = Random.Range(1, int.MaxValue);
                    LevelEditorApi.BakeField(field);
                }

                if (GUILayout.Button("Clear", GUILayout.Height(24f)))
                    LevelEditorApi.ClearField(field);
            }

            EditorGUILayout.HelpBox("Bake places real props under this field. Move or delete them freely; Bake again to start over.", MessageType.None);
        }
    }

    [CustomEditor(typeof(LevelProp))]
    [CanEditMultipleObjects]
    internal sealed class LevelPropEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var prop = (LevelProp)target;
            LevelProp prefab = LevelEditorApi.PrefabOf(prop);
            if (prefab != null && PropBaker.IsStale(prefab))
                EditorGUILayout.HelpBox("The baked maps, mass or collider are out of date with the art or settings.", MessageType.Warning);
            if (PropBaker.IsPlaceholder(prop))
                EditorGUILayout.HelpBox("Placeholder art. Drop a PNG named after this prop into its Art/Props folder to replace it.", MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (prefab != null && GUILayout.Button("Bake", GUILayout.Height(24f)))
                    LevelEditorApi.Bake(prefab, true);
                if (GUILayout.Button("Open Level Editor", GUILayout.Height(24f)))
                {
                    if (prefab != null)
                        LevelEditorState.instance.selectedProp = prefab;
                    LevelEditorWindow.Open();
                }
            }

            DrawDefaultInspector();
        }
    }
}
