using UnityEditor;

namespace CQC.Game.ShipDefinition.Editor
{
    [CustomEditor(typeof(ShipDatabase))]
    internal sealed class ShipDatabaseEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Ship browser ratings are worked out automatically from each ship's real profiles, " +
                "ranked against every ship here. They update whenever ships are added or removed or their tuning changes.", MessageType.Info);
        }
    }
}
