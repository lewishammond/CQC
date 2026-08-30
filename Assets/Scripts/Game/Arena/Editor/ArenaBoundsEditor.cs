using UnityEditor;
using UnityEngine;

namespace CQC.Game.Arena.Editor
{
    [CustomEditor(typeof(ArenaBounds))]
    public class ArenaBoundsEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            EditorGUILayout.Space();

            ArenaBounds arena = (ArenaBounds)target;
            Camera camera = GetCamera(arena);

            using (new EditorGUI.DisabledScope(camera == null))
            {
                if (GUILayout.Button("Snap Box Collider To Camera Bounds"))
                {
                    BoxCollider2D collider = arena.Collider != null
                        ? arena.Collider
                        : arena.GetComponent<BoxCollider2D>();

                    if (collider == null)
                    {
                        EditorUtility.DisplayDialog(
                            "Arena Bounds",
                            "Add a BoxCollider2D to the arena first.",
                            "OK");
                        return;
                    }

                    Undo.RecordObject(collider, "Snap Arena Bounds To Camera");
                    arena.SnapToCameraBounds(camera);
                    EditorUtility.SetDirty(collider);
                    EditorUtility.SetDirty(arena);
                }
            }

            if (camera == null)
                EditorGUILayout.HelpBox(
                    "Assign Bounds Camera, or tag a camera MainCamera.",
                    MessageType.Info);
        }

        private static Camera GetCamera(ArenaBounds arena)
        {
            SerializedProperty cameraProperty =
                new SerializedObject(arena).FindProperty("boundsCamera");

            Camera assignedCamera = cameraProperty.objectReferenceValue as Camera;
            if (assignedCamera != null)
                return assignedCamera;

            return Camera.main;
        }
    }
}
