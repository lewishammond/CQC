using System;
using System.Collections.Generic;
using System.Linq;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace CQC.Game.AI.Editor
{
    /// <summary>The "which input/action is this?" dropdown at the top of typed nodes.</summary>
    internal static class TypePickerField
    {
        public const string ClassName = "bot-type-picker";
        private const string Unpicked = "Pick…";

        public static void Attach(INodeView view, Func<string> currentId, IReadOnlyList<BotTypeInfo> choices, Action<string> setId,
            string tooltip)
        {
            if (view?.Root == null || view.Root.Q(className: ClassName) != null)
                return;
            var labels = choices.Select(c => c.MenuPath).ToList();
            BotTypeLibrary.TryGet(currentId(), out var current);
            var field = new DropdownField(labels, current != null ? labels.IndexOf(current.MenuPath) : -1) {
                tooltip = tooltip,
            };
            if (current == null)
                field.SetValueWithoutNotify(Unpicked);
            field.AddToClassList(ClassName);
            field.style.marginLeft = field.style.marginRight = 4;
            field.style.marginTop = field.style.marginBottom = 2;
            field.RegisterValueChangedCallback(change => {
                int index = labels.IndexOf(change.newValue);
                if (index < 0 || choices[index].Id == currentId())
                    return;
                setId(choices[index].Id);
            });
            NodeViewLayout.InsertAfter(view.Root, NodeViewLayout.Title, field);
        }
    }

    /// <summary>Where to put extra controls inside Graph Toolkit's node views.</summary>
    internal static class NodeViewLayout
    {
        public const string Title = "title-icon-container";
        public const string Ports = "port-container";

        /// <summary>
        /// Inserts <paramref name="element"/> after the named part (or at the end if the layout changed), and puts it
        /// back whenever the node view rebuilds its parts and drops it.
        /// </summary>
        public static void InsertAfter(VisualElement root, string partName, VisualElement element)
        {
            void Place()
            {
                if (element.parent == root)
                    return;
                element.RemoveFromHierarchy();
                var part = root.Q(partName);
                if (part != null && part.parent == root)
                    root.Insert(root.IndexOf(part) + 1, element);
                else
                    root.Add(element);
            }

            Place();
            root.schedule.Execute(Place).Every(200);
        }
    }

    internal sealed class InputNodeView : NodeView<InputNode>
    {
        public override void OnViewBuilt()
        {
            TypePickerField.Attach(View, () => Node.TypeId, BotTypeLibrary.Inputs, id => {
                Node.Graph.UndoBeginRecordGraph("Change Input");
                Node.SetType(id);
                Node.Graph.UndoEndRecordGraph();
            }, "Which input this node reads.");
        }
    }

    internal sealed class ActionNodeView : NodeView<ActionNode>
    {
        public override void OnViewBuilt()
        {
            TypePickerField.Attach(View, () => Node.TypeId, BotTypeLibrary.Actions, id => {
                Node.Graph.UndoBeginRecordGraph("Change Action");
                Node.SetType(id);
                Node.Graph.UndoEndRecordGraph();
            }, "What the bot does when this action wins.");
        }
    }

    internal sealed class ConsiderationNodeView : NodeView<ConsiderationNode>
    {
        public override void OnViewBuilt() => CurvePreview.Attach(View, Node);
    }

    internal sealed class CurveNodeView : NodeView<CurveNode>
    {
        public override void OnViewBuilt() => CurvePreview.Attach(View, Node);
    }

    /// <summary>
    /// A small live picture of a node's response curve. In Play Mode, the AI Debugger can feed it the selected bot's
    /// current input so a dot shows where on the curve the bot is.
    /// </summary>
    internal sealed class CurvePreview : VisualElement
    {
        public const string ClassName = "bot-curve-preview";
        private const int Samples = 48;

        /// <summary>Set by the AI Debugger: the live input value for a node id, or null.</summary>
        [NoAutoStaticsCleanup] public static Func<string, float?> LiveInput;

        private readonly INode node;
        private readonly float[] customSamples = new float[ResponseCurve.CustomSampleCount];
        private ResponseCurve curve;
        private bool hasCustom;
        private float? marker;

        private CurvePreview(INode node)
        {
            this.node = node;
            AddToClassList(ClassName);
            style.height = 56;
            style.marginLeft = style.marginRight = 6;
            style.marginTop = style.marginBottom = 4;
            style.backgroundColor = BotGraphColors.CurveBackground;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            schedule.Execute(Refresh).Every(250);
            Refresh();
        }

        public static void Attach(INodeView view, INode node)
        {
            if (view?.Root == null || view.Root.Q(className: ClassName) != null)
                return;
            NodeViewLayout.InsertAfter(view.Root, NodeViewLayout.Ports, new CurvePreview(node));
        }

        private void Refresh()
        {
            var next = CurveOptions.Read(node, out var custom);
            bool customNow = custom != null;
            if (customNow)
                ResponseCurve.Bake(custom, customSamples, 0);
            next.SampleOffset = 0;
            float? live = LiveInput?.Invoke(node.ID.ToString());
            if (!next.Equals(curve) || customNow || hasCustom || live != marker) {
                curve = next;
                hasCustom = customNow;
                marker = live;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            if (rect.width < 4f || rect.height < 4f)
                return;
            var painter = context.painter2D;
            const float pad = 3f;
            float width = rect.width - pad * 2f, height = rect.height - pad * 2f;
            Vector2 ToPixel(float x, float y) => new(pad + x * width, pad + (1f - y) * height);

            painter.strokeColor = BotGraphColors.CurveGrid;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(ToPixel(0f, 0f));
            painter.LineTo(ToPixel(1f, 0f));
            painter.MoveTo(ToPixel(0f, 0.5f));
            painter.LineTo(ToPixel(1f, 0.5f));
            painter.MoveTo(ToPixel(0.5f, 0f));
            painter.LineTo(ToPixel(0.5f, 1f));
            painter.Stroke();

            var samples = hasCustom ? customSamples : null;
            painter.strokeColor = BotGraphColors.CurveLine;
            painter.lineWidth = 2f;
            painter.BeginPath();
            for (int i = 0; i <= Samples; i++) {
                float x = i / (float)Samples;
                var point = ToPixel(x, curve.Evaluate(x, samples));
                if (i == 0)
                    painter.MoveTo(point);
                else
                    painter.LineTo(point);
            }
            painter.Stroke();

            if (marker.HasValue) {
                float x = Mathf.Clamp01(marker.Value);
                painter.fillColor = BotGraphColors.LiveMarker;
                painter.BeginPath();
                painter.Arc(ToPixel(x, curve.Evaluate(x, samples)), 3.5f, 0f, 360f);
                painter.Fill();
            }
        }
    }
}
