using UnityEditor;
using UnityEngine;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Editor.Inspectors
{
    /// <summary>Adds a live "current winner per brain" summary to the UtilityAgent inspector during Play.</summary>
    [CustomEditor(typeof(UtilityAgent))]
    public sealed class UtilityAgentEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var agent = (UtilityAgent)target;
            if (!Application.isPlaying || agent.BrainSet == null)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Decisions", EditorStyles.boldLabel);
            foreach (UtilityBrain brain in agent.BrainSet.Brains)
                EditorGUILayout.LabelField(brain.Name, brain.Current.ToString());

#if CQC_DEBUG_AI_DECISIONS
            if (GUILayout.Button("Open Utility AI Debugger"))
                EditorApplication.ExecuteMenuItem("Window/CQC/AI/Utility AI Debugger");
#else
            EditorGUILayout.HelpBox("Enable CQC_DEBUG_AI_DECISIONS on the Build Profile for the decision debugger.",
                MessageType.None);
#endif
        }
    }
}
