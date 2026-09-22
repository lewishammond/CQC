using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    public interface ISetCamera
    {
        void SetCamera(Camera camera);
    }

    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer))]
    public class ShapesCircleCutout : MaskableGraphic, ISetCamera
    {
        private const int SegmentCount = 96;

        [SerializeField] private Color overlayColor = new Color(0f, 0f, 0f, 0.75f);
        [Min(0f)] [SerializeField] private float cutoutRadius = 30f;
        [SerializeField] private Camera targetCamera;

        public void SetCamera(Camera camera)
        {
            targetCamera = camera;
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceCamera)
                canvas.worldCamera = camera;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            color = overlayColor;
            RectTransform rt = rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            Vector2 center = rect.center;
            // Extend beyond the Canvas bounds so the circular outer edge cannot expose corners.
            float outer = Mathf.Max(rect.width, rect.height) * 2f;
            // Noots are relative to this Canvas' camera viewport, not the desktop screen.
            float inner = Mathf.Min(rect.width, rect.height) * (cutoutRadius / Shapes.ShapesConfig.Instance.NOOTS_ACROSS_SCREEN);

            for (int i = 0; i < SegmentCount; i++)
            {
                float a0 = i * Mathf.PI * 2f / SegmentCount;
                float a1 = (i + 1) * Mathf.PI * 2f / SegmentCount;
                int start = vh.currentVertCount;
                AddVertex(vh, center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * inner);
                AddVertex(vh, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * inner);
                AddVertex(vh, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * outer);
                AddVertex(vh, center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * outer);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }
        }

        private void AddVertex(VertexHelper vh, Vector2 position) => vh.AddVert(position, color, Vector2.zero);

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            SetVerticesDirty();
        }
    }
}
