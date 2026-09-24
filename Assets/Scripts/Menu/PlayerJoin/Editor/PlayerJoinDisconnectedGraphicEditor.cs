using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace CQC.Game.Menu.PlayerJoin.EditorTools
{
    [CustomEditor(typeof(PlayerJoinDisconnectedGraphic))]
    internal sealed class PlayerJoinDisconnectedGraphicEditor : UnityEditor.Editor
    {
        private const string PreviewLabel = "Hold to preview disconnection";

        private Button m_PreviewButton;
        private SerializedProperty m_FlashInterval;
        private SerializedProperty m_ControllerIcon;
        private double m_PreviewStartedAt;
        private float m_PreviousAlpha;
        private bool m_IsPreviewing;

        public override VisualElement CreateInspectorGUI()
        {
            m_FlashInterval = serializedObject.FindProperty("flashInterval");
            m_ControllerIcon = serializedObject.FindProperty("controllerIcon");

            var root = new VisualElement();
            root.Add(new PropertyField(m_FlashInterval));
            root.Add(new PropertyField(m_ControllerIcon));

            m_PreviewButton = new Button { text = PreviewLabel };
            m_PreviewButton.tooltip = "Hold the mouse button down to flash this graphic in the Editor.";
            m_PreviewButton.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            m_PreviewButton.RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            m_PreviewButton.RegisterCallback<PointerCaptureOutEvent>(_ => StopPreview());
            m_PreviewButton.RegisterCallback<DetachFromPanelEvent>(_ => StopPreview());
            root.Add(m_PreviewButton);
            return root;
        }

        private void OnDisable()
        {
            StopPreview();
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0)
                return;

            BeginPreview();
            m_PreviewButton.CapturePointer(evt.pointerId);
            evt.StopImmediatePropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (!m_IsPreviewing)
                return;

            StopPreview();
            if (m_PreviewButton.HasPointerCapture(evt.pointerId))
                m_PreviewButton.ReleasePointer(evt.pointerId);
            evt.StopImmediatePropagation();
        }

        private void BeginPreview()
        {
            if (m_IsPreviewing || target is not PlayerJoinDisconnectedGraphic graphic || graphic == null)
                return;

            var canvasGroup = graphic.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                return;

            m_PreviousAlpha = canvasGroup.alpha;
            m_PreviewStartedAt = EditorApplication.timeSinceStartup;
            m_IsPreviewing = true;
            m_PreviewButton.text = "Release to stop preview";
            EditorApplication.update += UpdatePreview;
            UpdatePreview();
        }

        private void UpdatePreview()
        {
            if (target is not PlayerJoinDisconnectedGraphic graphic || graphic == null)
            {
                StopPreview();
                return;
            }

            var interval = Mathf.Max(0.05f, m_FlashInterval.floatValue);
            var phase = (int)((EditorApplication.timeSinceStartup - m_PreviewStartedAt) / interval);
            graphic.SetInspectorPreviewAlpha((phase & 1) == 0 ? 1f : 0f);
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }

        private void StopPreview()
        {
            if (!m_IsPreviewing)
                return;

            m_IsPreviewing = false;
            EditorApplication.update -= UpdatePreview;
            if (target is PlayerJoinDisconnectedGraphic graphic && graphic != null)
                graphic.StopInspectorPreview(m_PreviousAlpha);
            if (m_PreviewButton != null)
                m_PreviewButton.text = PreviewLabel;
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
    }
}
