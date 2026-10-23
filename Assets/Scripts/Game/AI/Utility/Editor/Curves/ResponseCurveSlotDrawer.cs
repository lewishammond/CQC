using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using CQC.Game.AI.Utility.Curves.Editor;
using CQC.Game.AI.Utility.Editor.Nodes;

namespace CQC.Game.AI.Utility.Editor.Curves
{
    /// <summary>A Value node's curve as a small chart. Click it to open the curve editor.</summary>
    [CustomPropertyDrawer(typeof(ResponseCurveSlot))]
    public sealed class ResponseCurveSlotDrawer : PropertyDrawer
    {
        private const long LiveRefreshMs = 100;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var view = new ResponseCurveView(compact: true) { tooltip = "Click to edit the curve." };
            view.style.height = 72f;
            view.style.minWidth = 160f;

            // The property is Graph Toolkit's drawing copy, which can lag behind edits made in the curve editor, so the
            // curve is read from the node itself whenever it can be found.
            Hash128 nodeId = default;
            void Sync()
            {
                if (!(ResponseCurveEditing.Read(property) is ResponseCurveSlot slot))
                    return;
                nodeId = slot.NodeId;
                ValueNode node = ValueNodeRegistry.Find(nodeId);
                view.Curve = node != null ? node.Curve : slot.Curve;
                view.SetAxis(node != null ? node.AxisLabel : slot.AxisLabel, node != null ? node.Unit : slot.Unit);
            }
            void OnCurveChanged(Hash128 id)
            {
                if (id == nodeId)
                    Sync();
            }

            Sync();
            view.TrackPropertyValue(property, _ => Sync());
            view.RegisterCallback<AttachToPanelEvent>(_ => ValueNodeRegistry.CurveChanged += OnCurveChanged);
            view.RegisterCallback<DetachFromPanelEvent>(_ => ValueNodeRegistry.CurveChanged -= OnCurveChanged);
            view.RegisterCallback<ClickEvent>(_ =>
            {
                if (ResponseCurveEditing.Read(property) is ResponseCurveSlot slot)
                {
                    if (ValueNodeRegistry.Find(slot.NodeId) == null)
                        Debug.LogWarning("Couldn't find this Value node. Change anything on the graph, then click the curve again.");
                    else
                        ResponseCurveWindow.Open(new ValueNodeCurveHost(slot.NodeId));
                }
            });
            view.schedule.Execute(() => view.Live = ResponseCurveLiveValues.Get(nodeId)).Every(LiveRefreshMs);
            return view;
        }
    }

    /// <summary>
    /// Reads a <see cref="ResponseCurveSlot"/> through its serialized property. That property belongs to a copy Graph
    /// Toolkit makes for drawing, so writes go through the node instead (<see cref="ValueNode.SetCurve"/>).
    /// </summary>
    internal static class ResponseCurveEditing
    {
        public static ResponseCurveSlot Read(SerializedProperty property)
        {
            try
            {
                property.serializedObject.Update();
                return property.boxedValue as ResponseCurveSlot;
            }
            catch (System.Exception)
            {
                // The node or graph went away (deleted, graph closed); the property is no longer valid.
                return null;
            }
        }
    }
}
