using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace CQC.Game.AI.Editor
{
    /// <summary>
    /// Builds a <c>.botbrain</c> graph from code, the same way a designer would in the editor: used by the default bot
    /// assets, the samples and tests. Everything it makes can be opened and edited by hand afterwards.
    /// </summary>
    internal sealed class BrainGraphBuilder
    {
        private BrainGraphBuilder(Graph graph) => Graph = graph;

        public Graph Graph { get; }

        public static BrainGraphBuilder Create(string path) => new(GraphDatabase.CreateGraph<BotBrainGraph>(path));

        /// <summary>A brain variable (a number difficulty profiles can change by name).</summary>
        public IVariable Variable(string name, float value) => Graph.CreateVariable(name, value, VariableKind.Local);

        /// <summary>A node reading <paramref name="variable"/>; returns its output.</summary>
        public IPort Read(IVariable variable, Vector2 position) => ((INode)Graph.AddVariableNode(variable, position)).GetOutputPort(0);

        public ActionNode Action(string typeId, Vector2 position, string name = null, float weight = 1f, float minCommit = 0f)
        {
            var node = new ActionNode();
            Graph.AddNode(node);
            node.Position = position;
            node.SetType(typeId);
            if (!string.IsNullOrEmpty(name))
                node.GetNodeOptionByName(ActionNode.NameOption)?.TrySetValue(name);
            if (minCommit > 0f)
                node.GetNodeOptionByName(ActionNode.MinCommitOption)?.TrySetValue(minCommit);
            if (!Mathf.Approximately(weight, 1f))
                Set(node, ActionNode.WeightPort, weight);
            return node;
        }

        /// <summary>An input node of type <paramref name="typeId"/>; returns its output.</summary>
        public IPort Input(string typeId, Vector2 position, params (string Port, float Value)[] settings)
        {
            var node = new InputNode();
            Graph.AddNode(node);
            node.Position = position;
            node.SetType(typeId);
            foreach (var (port, value) in settings)
                Set(node, port, value);
            return node.GetOutputPortByName(InputNodePorts.Value);
        }

        /// <summary>A formula node; each named input is wired from the matching port. Returns its output.</summary>
        public IPort Formula(string expression, Vector2 position, params (string Name, IPort Source)[] inputs)
        {
            var node = new FormulaNode();
            Graph.AddNode(node);
            node.Position = position;
            node.GetNodeOptionByName(FormulaNode.FormulaOption).TrySetValue(expression);
            node.DefineNode();
            foreach (var (name, source) in inputs)
                Graph.Connect(source, node.GetInputPortByName(name));
            return node.GetOutputPortByName(FormulaNode.OutputPort);
        }

        /// <summary>Adds a consideration to <paramref name="action"/> scoring <paramref name="source"/> through a curve.</summary>
        public ConsiderationNode Consider(ActionNode action, string name, IPort source,
            ResponseCurveType curve = ResponseCurveType.Linear, bool invert = false, float? xShift = null, float? slope = null,
            float? exponent = null, float? yShift = null)
        {
            int index = 0;
            foreach (var _ in action.BlockNodes)
                index++;
            action.CreateBlockNode<ConsiderationNode>(index);
            var consideration = (ConsiderationNode)action.GetBlock(index);
            consideration.GetNodeOptionByName(ConsiderationNode.NameOption)?.TrySetValue(name);
            consideration.GetNodeOptionByName(CurveOptions.Type)?.TrySetValue(curve);
            CurveOptions.ApplyPreset(consideration, curve);
            consideration.GetNodeOptionByName(CurveOptions.Invert)?.TrySetValue(invert);
            if (xShift.HasValue)
                consideration.GetNodeOptionByName(CurveOptions.XShift)?.TrySetValue(xShift.Value);
            if (slope.HasValue)
                consideration.GetNodeOptionByName(CurveOptions.Slope)?.TrySetValue(slope.Value);
            if (exponent.HasValue)
                consideration.GetNodeOptionByName(CurveOptions.Exponent)?.TrySetValue(exponent.Value);
            if (yShift.HasValue)
                consideration.GetNodeOptionByName(CurveOptions.YShift)?.TrySetValue(yShift.Value);
            if (source != null)
                Graph.Connect(source, consideration.GetInputPortByName(ConsiderationNode.ValuePort));
            return consideration;
        }

        /// <summary>Types a number into one of <paramref name="node"/>'s input ports.</summary>
        public static void Set(INode node, string port, float value) => node.GetInputPortByName(port)?.TrySetValue(value);

        /// <summary>Wires <paramref name="source"/> into one of <paramref name="node"/>'s input ports.</summary>
        public void Wire(IPort source, INode node, string port) => Graph.Connect(source, node.GetInputPortByName(port));

        public void Save() => GraphDatabase.SaveGraph(Graph);
    }
}
