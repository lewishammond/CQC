using System;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CQC.Game.AI.Utility.Editor
{
    /// <summary>
    /// Edits one Value node's curve: pick a shape (or custom points), tune it with sliders and read the result off a
    /// large chart labelled in the value's own units. Changes apply straight away and can be undone.
    /// </summary>
    public sealed class ResponseCurveWindow : EditorWindow
    {
        private const long LiveRefreshMs = 100;
        private static readonly ResponseShape[] Shapes = (ResponseShape[])Enum.GetValues(typeof(ResponseShape));

        private Hash128 m_NodeId;
        private IResponseCurve m_Curve;
        private ResponseCurveView m_View;
        private VisualElement m_ShapeRow, m_ShapeControls, m_PointsHelp;
        private FloatField m_From, m_To;
        private Slider m_Steepness, m_Midpoint, m_Low, m_High;
        private Toggle m_Flip;
        private VisualElement m_PointControls;
        private FloatField m_PointX, m_PointScore, m_InSlope, m_OutSlope;
        private Toggle m_Broken;
        private bool m_Syncing;

        public static void Open(Hash128 nodeId)
        {
            if (ValueNodeRegistry.Find(nodeId) == null)
            {
                Debug.LogWarning("Couldn't find this Value node. Change anything on the graph, then click the curve again.");
                return;
            }
            var window = GetWindow<ResponseCurveWindow>(utility: true, title: "Response Curve");
            window.minSize = new Vector2(520f, 460f);
            window.Bind(nodeId);
        }

        private void OnEnable() => Undo.undoRedoPerformed += Reload;

        private void OnDisable() => Undo.undoRedoPerformed -= Reload;

        private void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = root.style.paddingBottom = 8f;

            m_ShapeRow = new VisualElement();
            m_ShapeRow.style.flexDirection = FlexDirection.Row;
            m_ShapeRow.style.flexWrap = Wrap.Wrap;
            m_ShapeRow.style.marginBottom = 6f;
            foreach (ResponseShape shape in Shapes)
            {
                m_ShapeRow.Add(ShapeButton(ShapedResponseCurve.Name(shape), new ShapedResponseCurve(shape, 0f, 1f), () => PickShape(shape)));
            }
            m_ShapeRow.Add(ShapeButton("Custom points",
                new PointsResponseCurve(new Keyframe(0f, 0.1f), new Keyframe(0.35f, 0.8f), new Keyframe(0.7f, 0.4f), new Keyframe(1f, 0.9f)),
                PickPoints));
            root.Add(m_ShapeRow);

            m_View = new ResponseCurveView(compact: false) { EditPoints = true };
            m_View.style.flexGrow = 1f;
            m_View.PointsChanged += () => Store("Edit Curve Points");
            m_View.SelectionChanged += ShowSelectedPoint;
            m_View.DoubleClickedShape += EditAsPoints;
            m_View.tooltip = "Double-click a shape to copy it into custom points and edit those.";
            root.Add(m_View);

            m_PointsHelp = new Label("Drag a point to move it, and its gold handles to set how steeply the curve passes through it. " +
                                     "Double-click to add a point. Right-click a point for Smooth, Flat, Linear, Broken (separate slopes " +
                                     "each side) or Delete.");
            m_PointsHelp.style.color = Superficial35Palette.TextMuted;
            m_PointsHelp.style.marginTop = 6f;
            m_PointsHelp.style.whiteSpace = WhiteSpace.Normal;
            root.Add(m_PointsHelp);

            m_PointControls = new VisualElement { style = { marginTop = 4f } };
            var position = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            m_PointX = new FloatField("Point at") { tooltip = "The raw value this point sits at." };
            m_PointScore = new FloatField("Score") { tooltip = "The score at this point (0..1)." };
            m_PointX.style.flexGrow = m_PointScore.style.flexGrow = 1f;
            position.Add(m_PointX);
            position.Add(m_PointScore);
            var slopes = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            m_InSlope = new FloatField("Slope in") { tooltip = "Score change per raw unit as the curve arrives at this point." };
            m_OutSlope = new FloatField("Slope out") { tooltip = "Score change per raw unit as the curve leaves this point." };
            m_InSlope.style.flexGrow = m_OutSlope.style.flexGrow = 1f;
            slopes.Add(m_InSlope);
            slopes.Add(m_OutSlope);
            m_Broken = new Toggle("Broken") { tooltip = "Off: one slope through the point (smooth). On: separate slopes in and out (a corner)." };
            m_PointControls.Add(position);
            m_PointControls.Add(slopes);
            m_PointControls.Add(m_Broken);
            root.Add(m_PointControls);
            m_PointX.RegisterValueChangedCallback(e => EditPoint((curve, i, key) => { key.time = e.newValue; return key; }));
            m_PointScore.RegisterValueChangedCallback(e => EditPoint((curve, i, key) => { key.value = Mathf.Clamp01(e.newValue); return key; }));
            m_InSlope.RegisterValueChangedCallback(e => EditPoint((curve, i, key) =>
            {
                key.inTangent = e.newValue;
                if (!AnimationUtility.GetKeyBroken(curve, i))
                    key.outTangent = e.newValue;
                return key;
            }));
            m_OutSlope.RegisterValueChangedCallback(e => EditPoint((curve, i, key) =>
            {
                key.outTangent = e.newValue;
                if (!AnimationUtility.GetKeyBroken(curve, i))
                    key.inTangent = e.newValue;
                return key;
            }));
            m_Broken.RegisterValueChangedCallback(e =>
            {
                if (m_Syncing || !(m_Curve is PointsResponseCurve points) || m_View.SelectedIndex < 0)
                    return;
                AnimationUtility.SetKeyBroken(points.Points, m_View.SelectedIndex, e.newValue);
                Store("Break Curve Point");
            });

            m_ShapeControls = new VisualElement { style = { marginTop = 6f } };
            var range = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            m_From = new FloatField("From") { tooltip = "Raw value where the shape starts. Lower values score the same as this." };
            m_To = new FloatField("To") { tooltip = "Raw value where the shape ends. Higher values score the same as this." };
            m_From.style.flexGrow = m_To.style.flexGrow = 1f;
            range.Add(m_From);
            range.Add(m_To);
            m_ShapeControls.Add(range);
            m_Steepness = new Slider("Steepness", 0.1f, 5f) { showInputField = true, tooltip = "How sharp the bend is." };
            m_Midpoint = new Slider("Midpoint", 0f, 1f) { showInputField = true, tooltip = "Where along From..To the curve rises, peaks or steps (0 = From, 1 = To)." };
            m_Flip = new Toggle("Flip") { tooltip = "Mirror top to bottom: rising becomes falling, a peak becomes a dip." };
            m_Low = new Slider("Lowest score", 0f, 1f) { showInputField = true, tooltip = "Score at the bottom of the shape." };
            m_High = new Slider("Highest score", 0f, 1f) { showInputField = true, tooltip = "Score at the top of the shape." };
            m_ShapeControls.Add(m_Steepness);
            m_ShapeControls.Add(m_Midpoint);
            m_ShapeControls.Add(m_Flip);
            m_ShapeControls.Add(m_Low);
            m_ShapeControls.Add(m_High);
            root.Add(m_ShapeControls);

            m_From.RegisterValueChangedCallback(e => EditShape(s => s.From = e.newValue));
            m_To.RegisterValueChangedCallback(e => EditShape(s => s.To = e.newValue));
            m_Steepness.RegisterValueChangedCallback(e => EditShape(s => s.Steepness = e.newValue));
            m_Midpoint.RegisterValueChangedCallback(e => EditShape(s => s.Midpoint = e.newValue));
            m_Flip.RegisterValueChangedCallback(e => EditShape(s => s.Flip = e.newValue));
            m_Low.RegisterValueChangedCallback(e => EditShape(s => s.Low = e.newValue));
            m_High.RegisterValueChangedCallback(e => EditShape(s => s.High = e.newValue));

            root.schedule.Execute(UpdateLive).Every(LiveRefreshMs);
            Reload();
        }

        private VisualElement ShapeButton(string label, IResponseCurve example, Action pick)
        {
            var button = new Button(pick) { tooltip = label };
            button.style.width = 78f;
            button.style.height = 66f;
            button.style.paddingLeft = button.style.paddingRight = button.style.paddingTop = 2f;
            var preview = new ResponseCurveView(compact: true) { pickingMode = PickingMode.Ignore, Curve = example };
            preview.style.minHeight = 40f;
            preview.style.height = 40f;
            button.Add(preview);
            var caption = new Label(label) { pickingMode = PickingMode.Ignore };
            caption.style.fontSize = 10f;
            caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            button.Add(caption);
            button.userData = label;
            return button;
        }

        private void Bind(Hash128 nodeId)
        {
            m_NodeId = nodeId;
            Reload();
        }

        /// <summary>Reads the node's curve into the window (on open, and after Undo/Redo).</summary>
        private void Reload()
        {
            if (m_View == null || !m_NodeId.isValid)
                return;
            ValueNode node = ValueNodeRegistry.Find(m_NodeId);
            if (node == null)
            {
                Close();
                return;
            }
            titleContent = new GUIContent($"Curve: {node.AxisLabel}");
            m_Curve = node.Curve.Clone();
            m_View.SetAxis(node.AxisLabel, node.Unit);
            Show(m_Curve);
        }

        private void Show(IResponseCurve curve)
        {
            m_View.Curve = curve;
            bool shaped = curve is ShapedResponseCurve;
            m_ShapeControls.style.display = shaped ? DisplayStyle.Flex : DisplayStyle.None;
            m_PointsHelp.style.display = curve is PointsResponseCurve ? DisplayStyle.Flex : DisplayStyle.None;
            ShowSelectedPoint();

            string selected = curve is ShapedResponseCurve s ? ShapedResponseCurve.Name(s.Shape) : "Custom points";
            foreach (VisualElement button in m_ShapeRow.Children())
            {
                bool on = (string)button.userData == selected;
                button.style.borderTopColor = button.style.borderBottomColor = button.style.borderLeftColor = button.style.borderRightColor =
                    on ? UtilityAIGraphStyles.Value : new StyleColor(StyleKeyword.Null);
                button.style.borderTopWidth = button.style.borderBottomWidth = button.style.borderLeftWidth = button.style.borderRightWidth =
                    on ? 2f : new StyleFloat(StyleKeyword.Null);
            }

            if (!(curve is ShapedResponseCurve shape))
                return;
            m_Syncing = true;
            m_From.SetValueWithoutNotify(shape.From);
            m_To.SetValueWithoutNotify(shape.To);
            m_Steepness.SetValueWithoutNotify(shape.Steepness);
            m_Midpoint.SetValueWithoutNotify(shape.Midpoint);
            m_Flip.SetValueWithoutNotify(shape.Flip);
            m_Low.SetValueWithoutNotify(shape.Low);
            m_High.SetValueWithoutNotify(shape.High);
            m_Steepness.style.display = ShapedResponseCurve.UsesSteepness(shape.Shape) ? DisplayStyle.Flex : DisplayStyle.None;
            m_Midpoint.style.display = ShapedResponseCurve.UsesMidpoint(shape.Shape) ? DisplayStyle.Flex : DisplayStyle.None;
            m_Syncing = false;
        }

        // Keeps the X range and direction when switching, so only the shape changes.
        private void PickShape(ResponseShape shape)
        {
            if (m_Curve is ShapedResponseCurve current)
            {
                var next = (ShapedResponseCurve)current.Clone();
                next.Shape = shape;
                m_Curve = next;
            }
            else
            {
                bool falling = m_Curve != null && m_Curve.Evaluate(m_Curve.End) < m_Curve.Evaluate(m_Curve.Start);
                m_Curve = new ShapedResponseCurve(shape, m_Curve?.Start ?? 0f, m_Curve != null && m_Curve.End > m_Curve.Start ? m_Curve.End : 1f, falling);
            }
            Store("Change Curve Shape");
        }

        /// <summary>Copies the current shape into custom points, as it is now, so it can be edited point by point.</summary>
        private void EditAsPoints()
        {
            if (!(m_Curve is ShapedResponseCurve shape))
                return;
            m_Curve = shape.ToPoints();
            Store("Edit Shape As Points");
        }

        private void ShowSelectedPoint()
        {
            if (m_PointControls == null)
                return;
            int index = m_View.SelectedIndex;
            bool show = m_Curve is PointsResponseCurve && index >= 0;
            m_PointControls.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show)
                return;
            AnimationCurve curve = ((PointsResponseCurve)m_Curve).Points;
            Keyframe key = curve[index];
            m_Syncing = true;
            m_PointX.SetValueWithoutNotify(key.time);
            m_PointScore.SetValueWithoutNotify(key.value);
            m_InSlope.SetValueWithoutNotify(key.inTangent);
            m_OutSlope.SetValueWithoutNotify(key.outTangent);
            m_Broken.SetValueWithoutNotify(AnimationUtility.GetKeyBroken(curve, index));
            m_InSlope.SetEnabled(index > 0);
            m_OutSlope.SetEnabled(index < curve.length - 1);
            m_Syncing = false;
        }

        private void EditPoint(Func<AnimationCurve, int, Keyframe, Keyframe> edit)
        {
            if (m_Syncing || !(m_Curve is PointsResponseCurve points))
                return;
            int index = m_View.SelectedIndex;
            if (index < 0)
                return;
            m_View.SelectedIndex = points.Points.MoveKey(index, edit(points.Points, index, points.Points[index]));
            Store("Edit Curve Point");
        }

        private void PickPoints()
        {
            if (m_Curve is PointsResponseCurve)
                return;
            m_Curve = PointsResponseCurve.Sample(m_Curve ?? ResponseCurves.Default());
            Store("Use Custom Curve Points");
        }

        private void EditShape(Action<ShapedResponseCurve> edit)
        {
            if (m_Syncing || !(m_Curve is ShapedResponseCurve shape))
                return;
            edit(shape);
            Store("Edit Curve");
        }

        private void Store(string action)
        {
            ValueNode node = ValueNodeRegistry.Find(m_NodeId);
            if (node == null || m_Curve == null)
            {
                Debug.LogWarning("Couldn't save the curve: its node was deleted or the graph closed.");
                return;
            }
            node.SetCurve(m_Curve);
            node.RefreshHeader();
            ValueNodeRegistry.NotifyCurveChanged(m_NodeId);
            m_View.Curve = m_Curve;
            Show(m_Curve);
        }

        private void UpdateLive()
        {
            if (m_View != null)
                m_View.Live = ResponseCurveLiveValues.Get(m_NodeId);
        }
    }
}
