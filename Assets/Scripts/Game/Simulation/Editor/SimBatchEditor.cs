using System.IO;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Simulation.Editor
{
    /// <summary>Sim Batch inspector: the fields plus Run / Stop and links to the last report. Dev-only (CQC_SIM_HARNESS).</summary>
    [CustomEditor(typeof(SimBatch))]
    public sealed class SimBatchEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var batch = (SimBatch)target;
            string problem = batch.Validate();
            if (problem != null)
                EditorGUILayout.HelpBox(problem, MessageType.Warning);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(problem != null || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button($"Run {batch.VariantCount * batch.RunsPerVariant} matches"))
                        Debug.Log("[Sim] " + SimApi.RunBatch(AssetDatabase.GetAssetPath(batch)));
                }
                using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                {
                    if (GUILayout.Button("Stop", GUILayout.Width(60)))
                        SimApi.Stop();
                }
            }

            EditorGUILayout.HelpBox(SimApi.Status(), MessageType.None);
            string folder = SimApi.LastOutputFolder();
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Open report"))
                        Application.OpenURL("file:///" + Path.Combine(folder, "report.html").Replace(Path.DirectorySeparatorChar, '/'));
                    if (GUILayout.Button("Show folder"))
                        EditorUtility.RevealInFinder(Path.Combine(folder, "flags.md"));
                }
            }

            EditorGUILayout.Space();
            DrawDefaultInspector();
            if (EditorApplication.isPlaying)
                Repaint();
        }
    }
}
