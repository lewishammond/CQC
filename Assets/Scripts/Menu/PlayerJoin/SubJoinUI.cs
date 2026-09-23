using CQC.Game.Splitscreen;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    [RequireComponent(typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler))]
    public class SubJoinUI : MonoBehaviour
    {
        [SerializeField, Min(1)] private int playerCount = 1;

        private Canvas m_Canvas;
        private CanvasScaler m_Scaler;
        private RectTransform m_SafeArea;
        private Vector2 m_ReferenceResolution;
        private Vector2 m_SafeAreaOffsetMin;
        private Vector2 m_SafeAreaOffsetMax;

        public int PlayerCount => playerCount;

        public void Configure(Camera camera, float hudScale, SplitScreenPlayerUiManager.HudPadding padding)
        {
            CacheAuthoredLayout();

            m_Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            m_Canvas.worldCamera = camera;
            m_Canvas.planeDistance = 1f;

            m_Scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            m_Scaler.referenceResolution = new Vector2(
                m_ReferenceResolution.x,
                m_ReferenceResolution.y / Mathf.Clamp(hudScale, 0.5f, 2f));
            m_Scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            m_Scaler.matchWidthOrHeight = 1f;

            if (m_SafeArea != null)
            {
                m_SafeArea.offsetMin = m_SafeAreaOffsetMin + new Vector2(padding.left, padding.down);
                m_SafeArea.offsetMax = m_SafeAreaOffsetMax - new Vector2(padding.right, padding.up);
            }

            foreach (var cutout in GetComponentsInChildren<ShapesCircleCutout>(true))
                cutout.SetCamera(camera);
        }

        private void CacheAuthoredLayout()
        {
            if (m_Canvas != null)
                return;

            m_Canvas = GetComponent<Canvas>();
            m_Scaler = GetComponent<CanvasScaler>();
            m_ReferenceResolution = m_Scaler.referenceResolution;
            m_SafeArea = transform.Find("SafeArea") as RectTransform;

            if (m_SafeArea != null)
            {
                m_SafeAreaOffsetMin = m_SafeArea.offsetMin;
                m_SafeAreaOffsetMax = m_SafeArea.offsetMax;
            }
        }
    }
}
