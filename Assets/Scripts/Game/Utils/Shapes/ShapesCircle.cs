using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    [ExecuteAlways]
    [RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("UI/Shapes/Circle")]
    public sealed class ShapesCircle : MaskableGraphic
    {
        private const int DefaultSegmentCount = 96;
        private const int DefaultNootsAcrossScreen = 100;

        [Min(0f)] [SerializeField] private float radiusNoots = 30f;
        [Min(0f)] [SerializeField] private float thicknessNoots = 1f;
        [SerializeField] private bool fill;
        [Range(8, 256)] [SerializeField] private int segmentCount = DefaultSegmentCount;
        [SerializeField] private bool pulseEnabled = true;
        [Min(0f)] [SerializeField] private float pulseSpeed = 0.5f;
        [Range(0.01f, 1f)] [SerializeField] private float pulseTail = 0.2f;
        [SerializeField] private bool pulseClockwise;
        [ColorUsage(true, true)] [SerializeField] private Color pulseColor = Color.white;

        private void Update()
        {
            if (pulseEnabled && pulseSpeed > 0f && pulseTail > 0f)
                SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect rect = rectTransform.rect;
            Vector2 center = rect.center;
            float nootsAcrossScreen = Shapes.ShapesConfig.Instance != null
                ? Shapes.ShapesConfig.Instance.NOOTS_ACROSS_SCREEN
                : DefaultNootsAcrossScreen;
            float nootToCanvasUnit = Mathf.Min(rect.width, rect.height) / nootsAcrossScreen;
            float outerRadius = radiusNoots * nootToCanvasUnit;
            float innerRadius = fill ? 0f : Mathf.Max(0f, radiusNoots - thicknessNoots) * nootToCanvasUnit;
            int segments = Mathf.Max(8, segmentCount);

            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                int start = vh.currentVertCount;

                AddVertex(vh, center + PointOnCircle(a0, innerRadius));
                AddVertex(vh, center + PointOnCircle(a1, innerRadius));
                AddVertex(vh, center + PointOnCircle(a1, outerRadius));
                AddVertex(vh, center + PointOnCircle(a0, outerRadius));
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }

            AddPulse(vh, center, innerRadius, outerRadius, segments);
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            SetVerticesDirty();
        }

        private static Vector2 PointOnCircle(float angle, float radius)
        {
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        private void AddVertex(VertexHelper vh, Vector2 position)
        {
            vh.AddVert(position, color, Vector2.zero);
        }

        private void AddPulse(VertexHelper vh, Vector2 center, float ringInnerRadius, float ringOuterRadius, int ringSegments)
        {
            if (!pulseEnabled || fill || pulseSpeed <= 0f || pulseTail <= 0f)
                return;

            float direction = pulseClockwise ? -1f : 1f;
            float headAngle = Mathf.Repeat(Time.unscaledTime * pulseSpeed * direction, 1f) * Mathf.PI * 2f;
            int pulseSegments = Mathf.Max(4, Mathf.CeilToInt(ringSegments * pulseTail));
            float tailAngle = pulseTail * Mathf.PI * 2f;

            for (int i = 0; i < pulseSegments; i++)
            {
                float t0 = i / (float)pulseSegments;
                float t1 = (i + 1) / (float)pulseSegments;
                float a0 = headAngle - tailAngle * t0 * direction;
                float a1 = headAngle - tailAngle * t1 * direction;
                Color color0 = PulseColor(t0);
                Color color1 = PulseColor(t1);
                int start = vh.currentVertCount;

                AddVertex(vh, center + PointOnCircle(a0, ringInnerRadius), color0);
                AddVertex(vh, center + PointOnCircle(a1, ringInnerRadius), color1);
                AddVertex(vh, center + PointOnCircle(a1, ringOuterRadius), color1);
                AddVertex(vh, center + PointOnCircle(a0, ringOuterRadius), color0);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }
        }

        /// <summary>Colour of the travelling pulse (HDR).</summary>
        public Color Pulse
        {
            get => pulseColor;
            set
            {
                pulseColor = value;
                SetVerticesDirty();
            }
        }

        private Color PulseColor(float tailPosition)
        {
            Color result = pulseColor;
            result.a *= 1f - tailPosition;
            return result;
        }

        private void AddVertex(VertexHelper vh, Vector2 position, Color vertexColor)
        {
            vh.AddVert(position, vertexColor, Vector2.zero);
        }
    }
}
