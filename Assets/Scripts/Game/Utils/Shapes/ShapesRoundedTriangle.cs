using Shapes;
using UnityEngine;

namespace CQC.Game.Utils.Shapes {
    /// <summary>Draws a rounded, upward-pointing Shapes triangle with an optional outline in a UI rect.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("CQC/UI/Shapes Rounded Triangle")]
    public sealed class ShapesRoundedTriangle : ImmediateModePanel {
        [Header("Shape")]
        [Tooltip("Fallback width, only used when there is no RectTransform. Otherwise the RectTransform width is used.")]
        [Min(0f)]
        [SerializeField] private float width = 100f;
        [Tooltip("Fallback height, only used when there is no RectTransform. Otherwise the RectTransform height is used.")]
        [Min(0f)]
        [SerializeField] private float height = 100f;
        [Range(0f, 1f)]
        [SerializeField] private float roundness = 0.25f;
        [Tooltip("Counter-clockwise rotation in degrees around the rect centre. 0 points the apex up.")]
        [Range(-180f, 180f)]
        [SerializeField] private float angle;

        [Header("Fill")]
        [SerializeField] private bool showFill = true;
        [SerializeField] private Color fillColor = Color.white;

        [Header("Outline")]
        [SerializeField] private bool showOutline;
        [Min(0f)]
        [SerializeField] private float outlineThickness = 2f;
        [SerializeField] private Color outlineColor = Color.black;

        /// <summary>The RectTransform width if there is one, otherwise the serialized fallback width.</summary>
        public float Width {
            get => transform is RectTransform rectTransform ? rectTransform.rect.width : width;
            set {
                width = Mathf.Max(0f, value);
                if (transform is RectTransform rectTransform)
                    rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            }
        }

        /// <summary>The RectTransform height if there is one, otherwise the serialized fallback height.</summary>
        public float Height {
            get => transform is RectTransform rectTransform ? rectTransform.rect.height : height;
            set {
                height = Mathf.Max(0f, value);
                if (transform is RectTransform rectTransform)
                    rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }
        }

        public Vector2 Size {
            get => new(Width, Height);
            set {
                Width = value.x;
                Height = value.y;
            }
        }

        public float Roundness {
            get => roundness;
            set => roundness = Mathf.Clamp01(value);
        }

        /// <summary>Counter-clockwise rotation in degrees around the rect centre; 0 points the apex up.</summary>
        public float Angle {
            get => angle;
            set => angle = Mathf.Repeat(value + 180f, 360f) - 180f;
        }

        public bool ShowFill {
            get => showFill;
            set => showFill = value;
        }

        public Color FillColor {
            get => fillColor;
            set => fillColor = value;
        }

        public bool ShowOutline {
            get => showOutline;
            set => showOutline = value;
        }

        public float OutlineThickness {
            get => outlineThickness;
            set => outlineThickness = Mathf.Max(0f, value);
        }

        public Color OutlineColor {
            get => outlineColor;
            set => outlineColor = value;
        }

        public void SetOutline(bool show) {
            showOutline = show;
        }

        public void SetOutline(bool show, Color color, float thickness) {
            showOutline = show;
            outlineColor = color;
            OutlineThickness = thickness;
        }

        public override void DrawPanelShapes(Rect rect, ImCanvasContext context) {
            var panel = transform as RectTransform;
            float triangleWidth = panel != null ? rect.width : width;
            float triangleHeight = panel != null ? rect.height : height;
            if (triangleWidth <= 0f || triangleHeight <= 0f || ShapesOccluder.IsOccluded(panel))
                return;

            Vector2 center = rect.center;
            Vector2 halfSize = new(triangleWidth * 0.5f, triangleHeight * 0.5f);
            Vector3 a = center + Rotate(new Vector2(-halfSize.x, -halfSize.y), angle);
            Vector3 b = center + Rotate(new Vector2(0f, halfSize.y), angle);
            Vector3 c = center + Rotate(new Vector2(halfSize.x, -halfSize.y), angle);

            if (showFill)
                Draw.Triangle(a, b, c, roundness, ShapesDimmer.Apply(panel, fillColor));

            if (showOutline && outlineThickness > 0f)
                DrawOutsideOutline(a, b, c, ShapesDimmer.Apply(panel, outlineColor));
        }

        /// <summary>
        /// Shapes borders grow inwards, so the outline is drawn on a larger triangle: the same triangle grown
        /// about its incentre so every edge moves out by the outline thickness. Roundness is relative to the
        /// inradius, so it is recomputed to keep the corner radius growing by the same amount.
        /// </summary>
        private void DrawOutsideOutline(Vector2 a, Vector2 b, Vector2 c, Color color) {
            float sideA = Vector2.Distance(b, c);
            float sideB = Vector2.Distance(a, c);
            float sideC = Vector2.Distance(a, b);
            float perimeter = sideA + sideB + sideC;
            float area = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y)) * 0.5f;
            if (perimeter <= Mathf.Epsilon || area <= Mathf.Epsilon)
                return;

            Vector2 incentre = (sideA * a + sideB * b + sideC * c) / perimeter;
            float inradius = area * 2f / perimeter;
            float grownInradius = inradius + outlineThickness;
            float scale = grownInradius / inradius;
            float outlineRoundness = Mathf.Clamp01((roundness * inradius + outlineThickness) / grownInradius);

            Draw.TriangleBorder(
                incentre + (a - incentre) * scale,
                incentre + (b - incentre) * scale,
                incentre + (c - incentre) * scale,
                outlineThickness,
                outlineRoundness,
                color);
        }

        private static Vector2 Rotate(Vector2 point, float angleDegrees) {
            float radians = angleDegrees * Mathf.Deg2Rad;
            float cosine = Mathf.Cos(radians);
            float sine = Mathf.Sin(radians);
            return new Vector2(
                point.x * cosine - point.y * sine,
                point.x * sine + point.y * cosine);
        }

#if UNITY_EDITOR
        private void OnValidate() {
            width = Mathf.Max(0f, width);
            height = Mathf.Max(0f, height);
            roundness = Mathf.Clamp01(roundness);
            outlineThickness = Mathf.Max(0f, outlineThickness);
        }
#endif
    }
}
