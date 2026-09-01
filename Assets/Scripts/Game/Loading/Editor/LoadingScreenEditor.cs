using CQC.Game.Loading;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Loading.Editor
{
    [CustomEditor(typeof(LoadingScreen))]
    internal sealed class LoadingScreenEditor : UnityEditor.Editor
    {
        private float m_Progress = 0.5f;
        private string m_Status = "Loading scene";

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var loadingScreen = (LoadingScreen)target;
            EditorGUILayout.Space(10f);
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Preview the bar without entering Play mode. The preview uses the same output and fade presentation as runtime.",
                MessageType.Info);

            m_Progress = EditorGUILayout.Slider("Progress", m_Progress, 0f, 1f);
            m_Status = EditorGUILayout.TextField("Status", m_Status);

            if (GUILayout.Button("Preview Scrubbed State"))
                Preview(loadingScreen, m_Progress, m_Status, failed: false, isLoading: true);

            EditorGUILayout.BeginHorizontal();
            PreviewButton(loadingScreen, "0%", 0f);
            PreviewButton(loadingScreen, "25%", 0.25f);
            PreviewButton(loadingScreen, "50%", 0.5f);
            PreviewButton(loadingScreen, "75%", 0.75f);
            PreviewButton(loadingScreen, "100%", 1f);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Complete"))
                Preview(loadingScreen, 1f, "Loading complete", failed: false, isLoading: false);
            if (GUILayout.Button("Failed"))
                Preview(loadingScreen, m_Progress, "Unable to load game", failed: true, isLoading: false);
            if (GUILayout.Button("Clear Preview"))
            {
                Undo.RecordObject(loadingScreen, "Clear Loading Screen Preview");
                loadingScreen.ClearEditorPreview();
                EditorUtility.SetDirty(loadingScreen);
            }
            EditorGUILayout.EndHorizontal();
        }

        private void PreviewButton(LoadingScreen loadingScreen, string label, float progress)
        {
            if (GUILayout.Button(label))
                Preview(loadingScreen, progress, m_Status, failed: false, isLoading: progress < 1f);
        }

        private void Preview(LoadingScreen loadingScreen, float progress, string status, bool failed, bool isLoading)
        {
            Undo.RecordObject(loadingScreen, "Preview Loading Screen State");
            m_Progress = progress;
            m_Status = status;
            loadingScreen.SetEditorPreviewState(progress, status, failed, isLoading);
            EditorUtility.SetDirty(loadingScreen);
            SceneView.RepaintAll();
        }
    }
}
