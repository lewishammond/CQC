using UnityEditor;

namespace CQC.Game.Loading.Editor {
    [CustomEditor(typeof(SolarCitrusWaitingSpinner))]
    [CanEditMultipleObjects]
    internal sealed class SolarCitrusWaitingSpinnerEditor : UnityEditor.Editor {
        private SerializedProperty loopShape;
        private SerializedProperty markerShape;
        private SerializedProperty fillShape;
        private SerializedProperty resolution;
        private SerializedProperty fillResolution;
        private SerializedProperty loopRadius;
        private SerializedProperty scale;
        private SerializedProperty preserveAspectRatio;
        private SerializedProperty markerFill;
        private SerializedProperty rotationOffset;
        private SerializedProperty lineHighlightLift;
        private SerializedProperty symbolThickness;
        private SerializedProperty pulsesPerSecond;
        private SerializedProperty pulseLength;
        private SerializedProperty clockwise;
        private SerializedProperty highlightColor;
        private SerializedProperty primaryColor;
        private SerializedProperty trailColor;
        private SerializedProperty idleColor;

        private void OnEnable() {
            loopShape = serializedObject.FindProperty("loopShape");
            markerShape = serializedObject.FindProperty("markerShape");
            fillShape = serializedObject.FindProperty("fillShape");
            resolution = serializedObject.FindProperty("resolution");
            fillResolution = serializedObject.FindProperty("fillResolution");
            loopRadius = serializedObject.FindProperty("loopRadius");
            scale = serializedObject.FindProperty("scale");
            preserveAspectRatio = serializedObject.FindProperty("preserveAspectRatio");
            markerFill = serializedObject.FindProperty("markerFill");
            rotationOffset = serializedObject.FindProperty("rotationOffset");
            lineHighlightLift = serializedObject.FindProperty("lineHighlightLift");
            symbolThickness = serializedObject.FindProperty("symbolThickness");
            pulsesPerSecond = serializedObject.FindProperty("pulsesPerSecond");
            pulseLength = serializedObject.FindProperty("pulseLength");
            clockwise = serializedObject.FindProperty("clockwise");
            highlightColor = serializedObject.FindProperty("highlightColor");
            primaryColor = serializedObject.FindProperty("primaryColor");
            trailColor = serializedObject.FindProperty("trailColor");
            idleColor = serializedObject.FindProperty("idleColor");
        }

        public override void OnInspectorGUI() {
            serializedObject.Update();

            EditorGUILayout.LabelField("Geometry", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(loopShape);
            EditorGUILayout.PropertyField(markerShape);
            EditorGUILayout.PropertyField(resolution);
            EditorGUILayout.PropertyField(loopRadius);
            EditorGUILayout.PropertyField(scale);
            EditorGUILayout.PropertyField(preserveAspectRatio);
            EditorGUILayout.PropertyField(markerFill);

            if (loopShape.hasMultipleDifferentValues) {
                DrawAllShapeOptions();
            } else {
                DrawShapeOptions((SolarCitrusWaitingSpinner.LoopShape)loopShape.enumValueIndex);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Pulse", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(pulsesPerSecond);
            EditorGUILayout.PropertyField(pulseLength);
            EditorGUILayout.PropertyField(clockwise);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Superficial 35 Palette", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(highlightColor);
            EditorGUILayout.PropertyField(primaryColor);
            EditorGUILayout.PropertyField(trailColor);
            EditorGUILayout.PropertyField(idleColor);

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawShapeOptions(SolarCitrusWaitingSpinner.LoopShape shape) {
            bool isClosedShape = shape is SolarCitrusWaitingSpinner.LoopShape.Circle
                or SolarCitrusWaitingSpinner.LoopShape.Hexagon
                or SolarCitrusWaitingSpinner.LoopShape.Diamond
                or SolarCitrusWaitingSpinner.LoopShape.Square;

            if (shape != SolarCitrusWaitingSpinner.LoopShape.Line)
                EditorGUILayout.PropertyField(rotationOffset);

            if (isClosedShape) {
                EditorGUILayout.PropertyField(fillShape);
                if (fillShape.boolValue)
                    EditorGUILayout.PropertyField(fillResolution);
            } else if (shape == SolarCitrusWaitingSpinner.LoopShape.Line) {
                EditorGUILayout.PropertyField(lineHighlightLift);
            } else {
                DrawSymbolThickness();
            }
        }

        private void DrawAllShapeOptions() {
            EditorGUILayout.PropertyField(rotationOffset);
            EditorGUILayout.PropertyField(fillShape);
            EditorGUILayout.PropertyField(fillResolution);
            EditorGUILayout.PropertyField(lineHighlightLift);
            DrawSymbolThickness();
        }

        private void DrawSymbolThickness() {
            EditorGUILayout.PropertyField(
                symbolThickness,
                new UnityEngine.GUIContent("Thickness (Squares Per Side)"));
        }
    }
}
