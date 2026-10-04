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

        public bool TryGetLocalCircle(RectTransform relativeTo, out Vector2 center, out float radius)
        {
            center = default;
            radius = 0f;
            if (relativeTo == null)
                return false;

            Rect rect = rectTransform.rect;
            Vector3 worldCenter = rectTransform.TransformPoint(rect.center);
            Vector3 worldEdge = rectTransform.TransformPoint(rect.center + Vector2.right * GetInnerRadius(rect));
            center = relativeTo.InverseTransformPoint(worldCenter);
            radius = Vector2.Distance(center, relativeTo.InverseTransformPoint(worldEdge));
            return radius > 0f;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            color = overlayColor;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            Vector2 center = rect.center;
            // Extend beyond the Canvas bounds so the circular outer edge cannot expose corners.
            float outer = Mathf.Max(rect.width, rect.height) * 2f;
            // Noots are relative to this Canvas' camera viewport, not the desktop screen.
            float inner = GetInnerRadius(rect);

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

        private float GetInnerRadius(Rect rect)
        {
            float nootsAcrossScreen = Shapes.ShapesConfig.Instance != null
                ? Shapes.ShapesConfig.Instance.NOOTS_ACROSS_SCREEN
                : 100f;
            return Mathf.Min(rect.width, rect.height) * (cutoutRadius / nootsAcrossScreen);
        }

        // UVs normalised to the rect (outside 0-1 beyond it) so materials that sample UVs, like UI_Background, work.
        private void AddVertex(VertexHelper vh, Vector2 position)
        {
            Rect rect = rectTransform.rect;
            Vector2 uv = new Vector2(
                rect.width > 0f ? (position.x - rect.xMin) / rect.width : 0f,
                rect.height > 0f ? (position.y - rect.yMin) / rect.height : 0f);
            vh.AddVert(position, color, uv);
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            SetVerticesDirty();
        }
    }
}
