using CQC.Game.Utils.Shapes;
using Shapes;
using UnityEngine;

namespace CQC.Game.Loading {
    [DisallowMultipleComponent]
    [AddComponentMenu("CQC/Loading/Solar Citrus Waiting Spinner")]
    public sealed class SolarCitrusWaitingSpinner : ImmediateModePanel {
        public enum LoopShape {
            Circle,
            Hexagon,
            Diamond,
            Square,
            Line,
            Tick,
            Cross
        }

        public enum MarkerShape {
            Square,
            Circle
        }

        [Header("Geometry")]
        [SerializeField] private LoopShape loopShape = LoopShape.Hexagon;
        [SerializeField] private MarkerShape markerShape = MarkerShape.Square;
        [SerializeField] private bool fillShape;
        [SerializeField, Range(8, 64)] private int resolution = 16;
        [SerializeField, Range(3, 32)] private int fillResolution = 9;
        [SerializeField, Range(0.2f, 0.48f)] private float loopRadius = 0.43f;
        [SerializeField, Range(0.1f, 3f)] private float scale = 1f;
        [SerializeField] private bool preserveAspectRatio;
        [SerializeField, Range(0.15f, 1f)] private float markerFill = 0.62f;
        [SerializeField, Range(-180f, 180f)] private float rotationOffset;
        [SerializeField, Range(0f, 2f)] private float lineHighlightLift = 0.65f;
        [SerializeField, Range(0, 4)]
        [Tooltip("Number of additional square rows drawn on each side of a Tick or Cross stroke.")]
        private int symbolThickness = 1;

        [Header("Pulse")]
        [SerializeField, Min(0.1f)] private float pulsesPerSecond = 1.4f;
        [SerializeField, Range(2, 24)] private int pulseLength = 5;
        [SerializeField] private bool clockwise = true;

        [Header("Superficial 35 Palette")]
        [SerializeField, ColorUsage(true, true)] private Color highlightColor = new(131f / 255f, 219f / 255f, 206f / 255f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color primaryColor = new(79f / 255f, 167f / 255f, 184f / 255f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color trailColor = new(41f / 255f, 96f / 255f, 128f / 255f, 1f);
        [SerializeField, ColorUsage(true, true)] private Color idleColor = new(50f / 255f, 50f / 255f, 102f / 255f, 1f);

        private LoadingImmediateModeCanvas loadingCanvas;

        public override void OnEnable() {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
                return;

            loadingCanvas = canvas.GetComponent<LoadingImmediateModeCanvas>();
            if (loadingCanvas == null)
                loadingCanvas = canvas.gameObject.AddComponent<LoadingImmediateModeCanvas>();

            loadingCanvas.Add(this);
        }

        public override void OnDisable() {
            if (loadingCanvas != null)
                loadingCanvas.Remove(this);

            loadingCanvas = null;
        }

        public override void DrawPanelShapes(Rect rect, ImCanvasContext context) {
            if (rect.width <= 0f || rect.height <= 0f || ShapesOccluder.IsOccluded(transform as RectTransform))
                return;

            Vector2 radii = GetRadii(rect);
            float phase = CurrentTime * pulsesPerSecond * resolution;
            Vector2 center = rect.center;

            if (loopShape == LoopShape.Tick) {
                DrawTick(center, radii, phase);
                return;
            }

            if (loopShape == LoopShape.Cross) {
                DrawCross(center, radii, phase);
                return;
            }

            if (fillShape && loopShape != LoopShape.Line) {
                DrawFilledShape(center, radii, phase);
                return;
            }

            for (int index = 0; index < resolution; index++) {
                Vector2 position = center + GetLoopPosition(index, radii);
                Vector2 nextPosition = center + GetLoopPosition((index + 1) % resolution, radii);
                float markerSpacing = loopShape == LoopShape.Line
                    ? radii.x * 2f / (resolution - 1)
                    : Vector2.Distance(position, nextPosition);
                float markerSize = markerSpacing * markerFill;
                float distanceBehindPulse = Mathf.Repeat(phase - index, resolution);
                Color color = EvaluatePulseColor(distanceBehindPulse);

                if (loopShape == LoopShape.Line)
                    position.y += EvaluateLineLift(distanceBehindPulse) * markerSize * lineHighlightLift;

                DrawMarker(position, markerSize, color);
            }
        }

        private void DrawTick(Vector2 center, Vector2 radii, float phase) {
            Vector2 start = ScaleSymbolPoint(new Vector2(-0.9f, 0.05f), radii);
            Vector2 corner = ScaleSymbolPoint(new Vector2(-0.25f, -0.65f), radii);
            Vector2 end = ScaleSymbolPoint(new Vector2(0.9f, 0.65f), radii);
            float firstLength = Vector2.Distance(start, corner);
            float secondLength = Vector2.Distance(corner, end);
            float totalLength = firstLength + secondLength;
            float markerSpacing = totalLength / (resolution - 1);
            float markerSize = markerSpacing * markerFill;
            Vector2 firstTangent = (corner - start).normalized;
            Vector2 secondTangent = (end - corner).normalized;

            for (int index = 0; index < resolution; index++) {
                float progress = index / (float)(resolution - 1);
                if (!clockwise)
                    progress = 1f - progress;

                float distance = progress * totalLength;
                bool isFirstStroke = distance <= firstLength;
                Vector2 position = isFirstStroke
                    ? Vector2.Lerp(start, corner, distance / firstLength)
                    : Vector2.Lerp(corner, end, (distance - firstLength) / secondLength);
                Vector2 tangent = isFirstStroke ? firstTangent : secondTangent;
                float distanceBehindPulse = Mathf.Repeat(phase - index, resolution);
                DrawThickSymbolMarker(
                    center + position,
                    tangent,
                    markerSpacing,
                    markerSize,
                    EvaluatePulseColor(distanceBehindPulse));
            }
        }

        private void DrawCross(Vector2 center, Vector2 radii, float phase) {
            Vector2 topLeft = ScaleSymbolPoint(new Vector2(-0.8f, 0.8f), radii);
            Vector2 bottomRight = ScaleSymbolPoint(new Vector2(0.8f, -0.8f), radii);
            Vector2 bottomLeft = ScaleSymbolPoint(new Vector2(-0.8f, -0.8f), radii);
            Vector2 topRight = ScaleSymbolPoint(new Vector2(0.8f, 0.8f), radii);
            float markerSpacing = Vector2.Distance(topLeft, bottomRight) / (resolution - 1);
            float markerSize = markerSpacing * markerFill;
            Vector2 descendingTangent = (bottomRight - topLeft).normalized;
            Vector2 ascendingTangent = (topRight - bottomLeft).normalized;

            for (int index = 0; index < resolution; index++) {
                float progress = index / (float)(resolution - 1);
                if (!clockwise)
                    progress = 1f - progress;

                float distanceBehindPulse = Mathf.Repeat(phase - index, resolution);
                Color color = EvaluatePulseColor(distanceBehindPulse);
                DrawThickSymbolMarker(
                    center + Vector2.Lerp(topLeft, bottomRight, progress),
                    descendingTangent,
                    markerSpacing,
                    markerSize,
                    color);
                DrawThickSymbolMarker(
                    center + Vector2.Lerp(bottomLeft, topRight, progress),
                    ascendingTangent,
                    markerSpacing,
                    markerSize,
                    color);
            }
        }

        private void DrawThickSymbolMarker(
            Vector2 position,
            Vector2 tangent,
            float markerSpacing,
            float markerSize,
            Color color) {
            DrawMarker(position, markerSize, color);

            Vector2 normal = new(-tangent.y, tangent.x);
            for (int row = 1; row <= symbolThickness; row++) {
                Vector2 offset = normal * (markerSpacing * row);
                DrawMarker(position + offset, markerSize, color);
                DrawMarker(position - offset, markerSize, color);
            }
        }

        private Vector2 ScaleSymbolPoint(Vector2 point, Vector2 radii) {
            return Vector2.Scale(Rotate(point, rotationOffset), radii);
        }

        private Vector2 GetRadii(Rect rect) {
            if (!preserveAspectRatio)
                return new Vector2(rect.width, rect.height) * (loopRadius * scale);

            float radius = Mathf.Min(rect.width, rect.height) * loopRadius * scale;
            return new Vector2(radius, radius);
        }

        private void DrawFilledShape(Vector2 center, Vector2 radii, float phase) {
            Vector2 spacing = radii * 2f / (fillResolution - 1);
            float markerSize = Mathf.Min(spacing.x, spacing.y) * markerFill;

            for (int y = 0; y < fillResolution; y++) {
                for (int x = 0; x < fillResolution; x++) {
                    Vector2 normalizedPosition = new(
                        x / (float)(fillResolution - 1) * 2f - 1f,
                        y / (float)(fillResolution - 1) * 2f - 1f);

                    if (!IsInsideShape(normalizedPosition))
                        continue;

                    Vector2 position = center + Vector2.Scale(normalizedPosition, radii);
                    float markerPhase = GetAngularPhase(normalizedPosition) * resolution;
                    float distanceBehindPulse = Mathf.Repeat(phase - markerPhase, resolution);
                    DrawMarker(position, markerSize, EvaluatePulseColor(distanceBehindPulse));
                }
            }
        }

        private void DrawMarker(Vector2 position, float markerSize, Color color) {
            if (markerShape == MarkerShape.Circle)
                Draw.Disc(position, markerSize * 0.5f, color);
            else
                Draw.Rectangle(position, new Vector2(markerSize, markerSize), color);
        }

        private bool IsInsideShape(Vector2 point) {
            Vector2 rotatedPoint = Rotate(point, -rotationOffset);

            return loopShape switch {
                LoopShape.Circle => rotatedPoint.sqrMagnitude <= 1f,
                LoopShape.Square => Mathf.Max(Mathf.Abs(rotatedPoint.x), Mathf.Abs(rotatedPoint.y)) <= 1f,
                LoopShape.Diamond => Mathf.Abs(rotatedPoint.x) + Mathf.Abs(rotatedPoint.y) <= 1f,
                LoopShape.Hexagon => Mathf.Abs(rotatedPoint.y) <= 0.8660254f
                    && Mathf.Abs(rotatedPoint.x) + Mathf.Abs(rotatedPoint.y) * 0.5773503f <= 1f,
                _ => false
            };
        }

        private float GetAngularPhase(Vector2 position) {
            if (position.sqrMagnitude <= Mathf.Epsilon)
                return 0f;

            float angle = Mathf.Atan2(position.y, position.x) * Mathf.Rad2Deg;
            float startAngle = 90f + rotationOffset;
            float signedAngle = clockwise ? startAngle - angle : angle - startAngle;
            return Mathf.Repeat(signedAngle, 360f) / 360f;
        }

        private Vector2 GetLoopPosition(int index, Vector2 radii) {
            float progress = index / (float)resolution;
            float direction = clockwise ? -1f : 1f;
            float baseAngle = 90f + rotationOffset;

            if (loopShape == LoopShape.Line) {
                float lineProgress = index / (float)(resolution - 1);
                float x = Mathf.Lerp(-radii.x, radii.x, lineProgress);
                return new Vector2(x, -radii.y);
            }

            if (loopShape == LoopShape.Circle)
                return Vector2.Scale(Direction(baseAngle + direction * progress * 360f), radii);

            int sideCount = loopShape == LoopShape.Hexagon ? 6 : 4;
            float shapeOffset = loopShape switch {
                LoopShape.Hexagon => 30f,
                LoopShape.Square => 45f,
                _ => 0f
            };
            float sideProgress = progress * sideCount;
            int side = Mathf.FloorToInt(sideProgress);
            float sideT = sideProgress - side;
            float degreesPerSide = 360f / sideCount;
            Vector2 start = Direction(baseAngle + shapeOffset + direction * side * degreesPerSide);
            Vector2 end = Direction(baseAngle + shapeOffset + direction * (side + 1) * degreesPerSide);
            return Vector2.Scale(Vector2.Lerp(start, end, sideT), radii);
        }

        private static float EvaluateLineLift(float distanceBehindPulse) {
            if (distanceBehindPulse >= 1f)
                return 0f;

            return Mathf.Sin(distanceBehindPulse * Mathf.PI);
        }

        private static Vector2 Direction(float angleDegrees) {
            float angleRadians = angleDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angleRadians), Mathf.Sin(angleRadians));
        }

        private static Vector2 Rotate(Vector2 point, float angleDegrees) {
            float angleRadians = angleDegrees * Mathf.Deg2Rad;
            float cosine = Mathf.Cos(angleRadians);
            float sine = Mathf.Sin(angleRadians);
            return new Vector2(
                point.x * cosine - point.y * sine,
                point.x * sine + point.y * cosine);
        }

        private Color EvaluatePulseColor(float distanceBehindPulse) {
            if (distanceBehindPulse < 1f)
                return Color.Lerp(highlightColor, primaryColor, distanceBehindPulse);
            if (distanceBehindPulse < 2f)
                return Color.Lerp(primaryColor, trailColor, distanceBehindPulse - 1f);
            if (distanceBehindPulse < pulseLength)
                return Color.Lerp(trailColor, idleColor, (distanceBehindPulse - 2f) / (pulseLength - 2f));
            return idleColor;
        }

        private static float CurrentTime => Application.isPlaying
            ? Time.unscaledTime
            : Time.realtimeSinceStartup;

#if UNITY_EDITOR
        private void OnValidate() {
            pulsesPerSecond = Mathf.Max(0.1f, pulsesPerSecond);
            resolution = Mathf.Clamp(resolution, 8, 64);
            fillResolution = Mathf.Clamp(fillResolution, 3, 32);
            loopRadius = Mathf.Clamp(loopRadius, 0.2f, 0.48f);
            scale = Mathf.Clamp(scale, 0.1f, 3f);
            markerFill = Mathf.Clamp(markerFill, 0.15f, 1f);
            lineHighlightLift = Mathf.Clamp(lineHighlightLift, 0f, 2f);
            symbolThickness = Mathf.Clamp(symbolThickness, 0, 4);
            pulseLength = Mathf.Clamp(pulseLength, 2, Mathf.Min(24, resolution));
        }
#endif
    }
}
