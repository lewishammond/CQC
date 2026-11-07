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

    /// <summary>Marker inspector: flag bases pick their team from a dropdown instead of a raw index.</summary>
    [CustomEditor(typeof(LevelMarker))]
    [CanEditMultipleObjects]
    internal sealed class LevelMarkerEditor : UnityEditor.Editor
    {
        private static readonly GUIContent HillNumberLabel = new("Hill number",
            "King of the Hill: this hill's number. Fixed hill selection uses the lowest; each hill needs its own.");
        private static readonly GUIContent TeamLabel =new("Team", "The team whose base this is. Capture the Flag needs one base for team A and one for team B.");

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty role = serializedObject.FindProperty("role");
            SerializedProperty radius = serializedObject.FindProperty("radius");
            SerializedProperty index = serializedObject.FindProperty("index");

            EditorGUILayout.PropertyField(role);
            EditorGUILayout.PropertyField(radius);
            if (!role.hasMultipleDifferentValues && role.enumValueIndex >= 0 &&
                (CQC.Game.Maps.LevelMarkerRole)role.intValue == CQC.Game.Maps.LevelMarkerRole.FlagBase)
            {
                EditorGUI.showMixedValue = index.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                var team = (CQC.Game.Teams.TeamId)EditorGUILayout.EnumPopup(TeamLabel, (CQC.Game.Teams.TeamId)index.intValue);
                if (EditorGUI.EndChangeCheck())
                    index.intValue = (int)team;
                EditorGUI.showMixedValue = false;
                if (!index.hasMultipleDifferentValues && index.intValue is not (1 or 2))
                    EditorGUILayout.HelpBox("A flag base needs team A or B.", MessageType.Warning);
            }
            else if (!role.hasMultipleDifferentValues && role.enumValueIndex >= 0 &&
                     (CQC.Game.Maps.LevelMarkerRole)role.intValue == CQC.Game.Maps.LevelMarkerRole.ObjectiveZone)
            {
                // Hills are numbered from 1 for people; the index underneath starts at 0.
                EditorGUI.showMixedValue = index.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                int number = EditorGUILayout.IntField(HillNumberLabel, index.intValue + 1);
                if (EditorGUI.EndChangeCheck())
                    index.intValue = Mathf.Max(1, number) - 1;
                EditorGUI.showMixedValue = false;
            }
            else
            {
                EditorGUILayout.PropertyField(index);
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
