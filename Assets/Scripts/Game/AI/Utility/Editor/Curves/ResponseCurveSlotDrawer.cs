using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace CQC.Game.AI.Utility.Editor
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

            void Sync()
            {
                if (!(ResponseCurveEditing.Read(property) is ResponseCurveSlot slot))
                    return;
                view.Curve = slot.Curve;
                view.SetAxis(slot.AxisLabel, slot.Unit);
            }

            Sync();
            view.TrackPropertyValue(property, _ => Sync());
            view.RegisterCallback<ClickEvent>(_ =>
            {
                if (ResponseCurveEditing.Read(property) is ResponseCurveSlot slot)
                    ResponseCurveWindow.Open(slot.NodeId);
            });
            view.schedule.Execute(() =>
            {
                if (ResponseCurveEditing.Read(property) is ResponseCurveSlot slot)
                    view.Live = ResponseCurveLiveValues.Get(slot.NodeId);
            }).Every(LiveRefreshMs);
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
