#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipDefinition
{
    [CustomEditor(typeof(ShipRoster))]
    internal sealed class ShipRosterEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var databaseProp = serializedObject.FindProperty("database");
            var shipsProp = serializedObject.FindProperty("ships");

            EditorGUILayout.PropertyField(databaseProp);

            if (databaseProp.objectReferenceValue is ShipDatabase database)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Ships in database", EditorStyles.boldLabel);

                foreach (var ship in database.AllShips)
                {
                    if (ship == null)
                        continue;

                    var index = IndexOf(shipsProp, ship);
                    var label = ship.IncludeInDemo ? ship.DisplayName : $"{ship.DisplayName}  (not in Demo)";
                    var inRoster = EditorGUILayout.ToggleLeft(label, index >= 0);
                    if (inRoster == (index >= 0))
                        continue;

                    if (inRoster)
                    {
                        shipsProp.InsertArrayElementAtIndex(shipsProp.arraySize);
                        shipsProp.GetArrayElementAtIndex(shipsProp.arraySize - 1).objectReferenceValue = ship;
                    }
                    else
                    {
                        shipsProp.DeleteArrayElementAtIndex(index);
                    }
                }
            }
            else
            {
                EditorGUILayout.HelpBox("Assign a Ship Database to choose ships from it.", MessageType.Info);
            }

            EditorGUILayout.Space();
            // The list itself sets the browse order; reorder it here.
            EditorGUILayout.PropertyField(shipsProp, new GUIContent("Roster (browse order)"), true);

            serializedObject.ApplyModifiedProperties();
        }

        private static int IndexOf(SerializedProperty list, Object ship)
        {
            for (var i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == ship)
                    return i;
            }

            return -1;
        }
    }
}
#endif
