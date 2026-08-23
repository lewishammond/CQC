using UnityEngine;
using UnityEngine.UI;

namespace CQC.FairVoronoiSplitScreen
{
    internal sealed class FairVoronoiCellGraphic : Graphic
    {
        private Vector2[] polygon;
        private RenderTexture texture;

        public void SetCell(Vector2[] normalizedPolygon, RenderTexture source)
        {
            polygon = normalizedPolygon;
            texture = source;
            SetVerticesDirty();
            SetMaterialDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (polygon == null || polygon.Length < 3)
                return;

            var width = rectTransform.rect.width;
            var height = rectTransform.rect.height;
            for (var i = 0; i < polygon.Length; i++)
            {
                var point = polygon[i];
                var vertex = UIVertex.simpleVert;
                vertex.color = color;
                vertex.position = new Vector3(point.x * width, point.y * height, 0f);
                vertex.uv0 = point;
                vertexHelper.AddVert(vertex);
            }
            for (var i = 1; i < polygon.Length - 1; i++)
                vertexHelper.AddTriangle(0, i, i + 1);
        }

        public override Texture mainTexture => texture != null ? texture : s_WhiteTexture;
    }
}
