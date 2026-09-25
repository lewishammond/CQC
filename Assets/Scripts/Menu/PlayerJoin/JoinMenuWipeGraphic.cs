using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>A full-screen navy curtain with staggered, pixel-stepped orange edges.</summary>
    public sealed class JoinMenuWipeGraphic : Graphic
    {
        private const int BandCount = 24;
        private const int HorizontalSteps = 48;
        private static readonly Color32 Curtain = new(9, 9, 15, 255);
        private static readonly Color32 Edge = new(227, 119, 61, 255);

        private float m_Progress;

        public void SetProgress(float progress)
        {
            m_Progress = Mathf.Clamp01(progress);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (m_Progress >= 1f)
                return;

            var area = GetPixelAdjustedRect();
            var bandHeight = area.height / BandCount;
            var stepWidth = area.width / HorizontalSteps;
            var eased = m_Progress * m_Progress * (3f - 2f * m_Progress);

            for (var band = 0; band < BandCount; band++)
            {
                // Stagger neighboring rows by a few pixels, like the JoinUI's blocky linework.
                var offset = ((band * 7) % 5 - 2) * 0.012f;
                var revealed = Mathf.Clamp01(eased + offset * Mathf.Sin(m_Progress * Mathf.PI));
                var edgeX = area.xMin + Mathf.Floor(revealed * HorizontalSteps) * stepWidth;
                var bottom = area.yMin + band * bandHeight;
                var top = bottom + bandHeight;

                AddQuad(vertices, edgeX, bottom, area.xMax, top, Curtain);
                if (m_Progress > 0f && edgeX < area.xMax)
                    AddQuad(vertices, edgeX, bottom, Mathf.Min(edgeX + stepWidth * 0.35f, area.xMax),
                        top, Edge);
            }
        }

        private static void AddQuad(VertexHelper vertices, float left, float bottom,
            float right, float top, Color32 tint)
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
