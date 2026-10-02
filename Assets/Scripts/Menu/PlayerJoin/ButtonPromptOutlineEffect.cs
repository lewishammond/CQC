using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Draws a tinted copy of a sliced graphic behind it, pushed outwards from the centre. Corner vertices
    /// only translate, so the outline keeps the sprite's corner radius and hugs the box at an even thickness.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    [NoAutoStaticsCleanup]
    public sealed class ButtonPromptOutlineEffect : BaseMeshEffect
    {
        private static readonly float[] Layers = { 1f, 0.6f, 0.25f, 0f };
        private static readonly List<UIVertex> Original = new();
        private static readonly List<UIVertex> Combined = new();

        [SerializeField] private Color color = Color.white;
        [SerializeField, Min(0f)] private float size = 4f;

        public void Configure(Color outlineColor, float outlineSize)
        {
            color = outlineColor;
            size = outlineSize;
            if (graphic != null)
                graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0)
                return;

            vh.GetUIVertexStream(Original);
            Vector2 center = graphic.rectTransform.rect.center;
            Color32 tint = color;

            // Outline layers first so they sit behind the original geometry. The inner layers fill the seam that
            // the sprite's anti-aliased edge would otherwise leave between the pill and the outer ring.
            Combined.Clear();
            foreach (float scale in Layers)
            {
                float offset = size * scale;
                foreach (UIVertex source in Original)
                {
                    UIVertex v = source;
                    v.position.x += v.position.x < center.x ? -offset : offset;
                    v.position.y += v.position.y < center.y ? -offset : offset;
                    v.color = tint;
                    Combined.Add(v);
                }
            }

            Combined.AddRange(Original);
            vh.Clear();
            vh.AddUIVertexTriangleStream(Combined);
        }
    }
}
