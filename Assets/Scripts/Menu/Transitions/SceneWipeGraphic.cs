using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.Transitions
{
    /// <summary>
    /// Full-screen navy curtain with staggered, pixel-stepped orange edges. Covering sweeps it in from the left;
    /// revealing sweeps it out to the right, so a cover then reveal reads as one continuous pass.
    /// Each instance draws one layer so the curtain can use its own material (the edge ignores it).
    /// </summary>
    public sealed class SceneWipeGraphic : Graphic
    {
        public enum Layer { Curtain, Edge }

        private const int BandCount = 24;
        private const int HorizontalSteps = 48;
        private static readonly Color32 Curtain = new(255, 255, 255, 255);
        private static readonly Color32 Edge = new(227, 119, 61, 255);

        private float m_Progress;
        private bool m_Covering;
        private Layer m_Layer;
        private Rect m_Area;

        public Layer DrawLayer {
            get => m_Layer;
            set {
                m_Layer = value;
                SetVerticesDirty();
            }
        }

        /// <param name="covering">True while the curtain closes over the screen, false while it opens.</param>
        /// <param name="progress">0 to 1 through the current phase.</param>
        public void SetState(bool covering, float progress)
        {
            m_Covering = covering;
            m_Progress = Mathf.Clamp01(progress);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (m_Covering ? m_Progress <= 0f : m_Progress >= 1f)
                return;

            var area = GetPixelAdjustedRect();
            m_Area = area;
            var bandHeight = area.height / BandCount;
            var stepWidth = area.width / HorizontalSteps;
            var edgeWidth = stepWidth * 0.35f;
            var eased = m_Progress * m_Progress * (3f - 2f * m_Progress);
            var showEdge = m_Progress > 0f && m_Progress < 1f;

            for (var band = 0; band < BandCount; band++) {
                // Stagger neighbouring rows by a few steps; sin() lines every row up again at both ends.
                var offset = ((band * 7) % 5 - 2) * 0.012f;
                var swept = Mathf.Clamp01(eased + offset * Mathf.Sin(m_Progress * Mathf.PI));
                var edgeX = area.xMin + Mathf.Floor(swept * HorizontalSteps) * stepWidth;
                var bottom = area.yMin + band * bandHeight;
                var top = bottom + bandHeight;

                if (m_Layer == Layer.Curtain) {
                    if (m_Covering)
                        AddQuad(vertices, area.xMin, bottom, edgeX, top, Curtain);
                    else
                        AddQuad(vertices, edgeX, bottom, area.xMax, top, Curtain);
                } else if (showEdge) {
                    if (m_Covering)
                        AddQuad(vertices, Mathf.Max(edgeX - edgeWidth, area.xMin), bottom, edgeX, top, Edge);
                    else
                        AddQuad(vertices, edgeX, bottom, Mathf.Min(edgeX + edgeWidth, area.xMax), top, Edge);
                }
            }
        }

        private void AddQuad(VertexHelper vertices, float left, float bottom, float right, float top, Color32 tint)
        {
            if (right <= left)
                return;

            var first = vertices.currentVertCount;
            var vertex = UIVertex.simpleVert;
            vertex.color = tint;
            AddCorner(vertices, ref vertex, left, bottom);
            AddCorner(vertices, ref vertex, left, top);
            AddCorner(vertices, ref vertex, right, top);
            AddCorner(vertices, ref vertex, right, bottom);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first, first + 2, first + 3);
        }

        // UVs span the whole screen so the curtain material lines up with the full-screen menu background.
        private void AddCorner(VertexHelper vertices, ref UIVertex vertex, float x, float y)
        {
            vertex.position = new Vector3(x, y);
            vertex.uv0 = new Vector2((x - m_Area.xMin) / m_Area.width, (y - m_Area.yMin) / m_Area.height);
            vertices.AddVert(vertex);
        }
    }
}
