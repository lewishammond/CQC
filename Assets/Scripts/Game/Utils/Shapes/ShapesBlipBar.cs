using CQC.Game.UI.Palette;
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
            Circle,
            /// <summary>Chunky pixel blocks: sizes snap to <c>pixelSize</c>, a 1-pixel Black shadow row, palette-snapped fill.</summary>
            Pixel
        }

        [Header("Blips")]
        [Min(0)]
        [SerializeField] private int blipCount = 5;
        [Min(0)]
        [SerializeField] private int activatedCount = 3;
        [SerializeField] private BlipShape shape = BlipShape.RoundedRectangle;
        [Range(0.1f, 1f)]
        [SerializeField] private float blipFill = 0.75f;
        [Min(1f)]
        [SerializeField, Tooltip("Pixel shape only: size of one art pixel in canvas units.")]
        private float pixelSize = 4f;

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
            Color activeFill = EvaluateFillColor(active, blipCount);
            Color inactiveFill = inactiveColor;
            float unit = 0f;
            if (shape == BlipShape.Pixel) {
                // Gradient blends land between swatches; snap so the bar steps through real palette colours.
                activeFill = Superficial35PaletteUtility.Nearest(activeFill);
                inactiveFill = Superficial35PaletteUtility.Nearest(inactiveFill);
                // Shapes draws in its own units, so convert the canvas-space pixel size into this rect's units.
                float canvasWidth = panel != null ? panel.rect.width : rect.width;
                unit = pixelSize * (canvasWidth > 0f ? rect.width / canvasWidth : 1f);
                size = new Vector2(Snap(size.x, unit), Snap(size.y, unit));
            }
            Color activeBlipColor = ShapesDimmer.Apply(panel, activeFill);
            Color inactiveBlipColor = ShapesDimmer.Apply(panel, inactiveFill);
            Color outlineColor = ShapesDimmer.Apply(panel, Superficial35Palette.Black);

            for (int index = 0; index < blipCount; index++) {
                Vector2 center = new(firstCenter + step * index, y);
                Color color = index < active ? activeBlipColor : inactiveBlipColor;
                if (shape == BlipShape.Pixel)
                    DrawPixelBlip(SnapPoint(center, rect.min, unit), size, unit, color, outlineColor);
                else
                    DrawBlip(center, size, radius, color);
            }
        }

        private Color EvaluateFillColor(int active, int count) {
            float fill = count > 0 ? (float)active / count : 0f;
            return fillGradient != null ? fillGradient.Evaluate(fill) : Color.Lerp(inactiveColor, activeColor, fill);
        }

        private static float Snap(float value, float unit) => Mathf.Max(unit, Mathf.Round(value / unit) * unit);

        // Snaps relative to the bar's corner so every blip lands on the same pixel grid.
        private static Vector2 SnapPoint(Vector2 point, Vector2 origin, float unit) =>
            origin + new Vector2(Mathf.Round((point.x - origin.x) / unit) * unit, Mathf.Round((point.y - origin.y) / unit) * unit);

        // A solid block on the pixel grid with a one-pixel shadow row along the bottom, like the ship sprites' shading.
        private static void DrawPixelBlip(Vector2 center, Vector2 size, float unit, Color fill, Color shadow) {
            var block = new Rect(center - size * 0.5f, size);
            Draw.Rectangle(block, 0f, fill);
            if (block.height > unit * 2f)
                Draw.Rectangle(new Rect(block.xMin, block.yMin, block.width, unit), 0f, shadow);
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
            pixelSize = Mathf.Max(1f, pixelSize);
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
