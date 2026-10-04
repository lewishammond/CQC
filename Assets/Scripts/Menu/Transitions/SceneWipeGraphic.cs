using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.Transitions
{
    /// <summary>
    /// Full-screen navy curtain with staggered, pixel-stepped orange edges. Covering sweeps it in from the left;
    /// revealing sweeps it out to the right, so a cover then reveal reads as one continuous pass.
    /// </summary>
    public sealed class SceneWipeGraphic : Graphic
    {
        private const int BandCount = 24;
        private const int HorizontalSteps = 48;
        private static readonly Color32 Curtain = new(9, 9, 15, 255);
        private static readonly Color32 Edge = new(227, 119, 61, 255);

        private float m_Progress;
        private bool m_Covering;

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

                if (m_Covering) {
                    AddQuad(vertices, area.xMin, bottom, edgeX, top, Curtain);
                    if (showEdge)
                        AddQuad(vertices, Mathf.Max(edgeX - edgeWidth, area.xMin), bottom, edgeX, top, Edge);
                } else {
                    AddQuad(vertices, edgeX, bottom, area.xMax, top, Curtain);
                    if (showEdge)
                        AddQuad(vertices, edgeX, bottom, Mathf.Min(edgeX + edgeWidth, area.xMax), top, Edge);
                }
            }
        }

        private static void AddQuad(VertexHelper vertices, float left, float bottom, float right, float top, Color32 tint)
        {
            if (right <= left)
                return;

            var first = vertices.currentVertCount;
            var vertex = UIVertex.simpleVert;
            vertex.color = tint;
            vertex.position = new Vector3(left, bottom);
            vertices.AddVert(vertex);
            vertex.position = new Vector3(left, top);
            vertices.AddVert(vertex);
            vertex.position = new Vector3(right, top);
            vertices.AddVert(vertex);
            vertex.position = new Vector3(right, bottom);
            vertices.AddVert(vertex);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first, first + 2, first + 3);
        }
    }
}
