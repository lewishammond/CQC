using Shapes;
using UnityEngine;

namespace CQC.Game.Utils.Shapes {
    /// <summary>Draws a row of automatically fitted active/inactive Shapes blips in a UI rect.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("CQC/UI/Shapes Blip Bar")]
    public sealed class ShapesBlipBar : ImmediateModePanel {
        public enum BlipShape {
            RoundedRectangle,
            Square,
            Circle
        }

        [Header("Blips")]
        [Min(0)]
        [SerializeField] private int blipCount = 5;
        [Min(0)]
        [SerializeField] private int activatedCount = 3;
        [SerializeField] private BlipShape shape = BlipShape.RoundedRectangle;
        [Range(0.1f, 1f)]
        [SerializeField] private float blipFill = 0.75f;

        [Header("Colours")]
        [SerializeField] private Gradient fillGradient;
        [HideInInspector]
        [SerializeField] private Color activeColor = new(1f, 0.78f, 0.05f, 1f);
        [HideInInspector]
        [SerializeField] private Color inactiveColor = new(0.12f, 0.16f, 0.22f, 1f);

        public int BlipCount {
            get => blipCount;
            set => blipCount = Mathf.Max(0, value);
        }

        public int ActivatedCount {
            get => activatedCount;
            set => activatedCount = Mathf.Clamp(value, 0, blipCount);
        }

        public BlipShape Shape {
            get => shape;
            set => shape = value;
        }

        public Color ActiveColor {
            get => activeColor;
            set => activeColor = value;
        }

        public Color InactiveColor {
            get => inactiveColor;
            set => inactiveColor = value;
        }

        public Gradient FillGradient {
            get => fillGradient;
            set => fillGradient = value;
        }

        public override void DrawPanelShapes(Rect rect, ImCanvasContext context) {
            if (rect.width <= 0f || rect.height <= 0f || blipCount <= 0
                || ShapesOccluder.IsOccluded(transform as RectTransform))
                return;

            int active = Mathf.Clamp(activatedCount, 0, blipCount);
            float gap = Mathf.Min(rect.height * 0.35f, rect.width / Mathf.Max(1f, blipCount * 4f));
            float width = (rect.width - gap * (blipCount - 1)) / blipCount;
            if (width <= 0f)
                return;

            Vector2 size = new(width * blipFill, rect.height * blipFill);
            float step = width + gap;
            float firstCenter = rect.xMin + width * 0.5f;
            float y = rect.center.y;
            float radius = Mathf.Min(size.x, size.y) * 0.25f;
            var panel = transform as RectTransform;
            Color activeBlipColor = ShapesDimmer.Apply(panel, EvaluateFillColor(active, blipCount));
            Color inactiveBlipColor = ShapesDimmer.Apply(panel, inactiveColor);

            for (int index = 0; index < blipCount; index++) {
                Vector2 center = new(firstCenter + step * index, y);
                Color color = index < active ? activeBlipColor : inactiveBlipColor;
                DrawBlip(center, size, radius, color);
            }
        }

        private Color EvaluateFillColor(int active, int count) {
            float fill = count > 0 ? (float)active / count : 0f;
            return fillGradient != null ? fillGradient.Evaluate(fill) : Color.Lerp(inactiveColor, activeColor, fill);
        }

        private void DrawBlip(Vector2 center, Vector2 size, float radius, Color color) {
            switch (shape) {
                case BlipShape.Circle:
                    Draw.Disc(center, radius, color);
                    break;
                case BlipShape.Square:
                    Draw.Rectangle(new Rect(center - size * 0.5f, size), 0f, color);
                    break;
                default:
                    Draw.Rectangle(new Rect(center - size * 0.5f, size), radius, color);
                    break;
            }
        }

#if UNITY_EDITOR
        private void OnValidate() {
            blipCount = Mathf.Max(0, blipCount);
            activatedCount = Mathf.Clamp(activatedCount, 0, blipCount);
            blipFill = Mathf.Clamp(blipFill, 0.1f, 1f);
            fillGradient ??= CreateFillGradient(inactiveColor, activeColor);
        }

        private static Gradient CreateFillGradient(Color inactive, Color active) {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(inactive, 0f), new GradientColorKey(active, 1f) },
                new[] { new GradientAlphaKey(inactive.a, 0f), new GradientAlphaKey(active.a, 1f) });
            return gradient;
        }
#endif
    }
}
