using System.Collections.Generic;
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
        // Rough node sizes in graph units, for Layout.
        private const float ActionBaseHeight = 260f;
        private const float PortHeight = 26f;
        private const float ConsiderationHeight = 180f;
        private const float NodeBaseHeight = 120f;
        private const float ColumnWidth = 420f;
        private const float Gap = 80f;

        // Layout columns end at these: actions, and brain parts' outputs.
        private readonly List<INode> roots = new();

        private BrainGraphBuilder(Graph graph) => Graph = graph;

        public Graph Graph { get; }

        public static BrainGraphBuilder Create(string path) => new(GraphDatabase.CreateGraph<BotBrainGraph>(path));

        /// <summary>A new brain part (<c>.botbrainpart</c>): a reusable piece of graph with its own inputs and outputs.</summary>
        public static BrainGraphBuilder CreatePart(string path) => new(GraphDatabase.CreateGraph<BotBrainPartGraph>(path));

        /// <summary>Empties the existing graph at <paramref name="path"/> (keeping the asset and its references) to rebuild it.</summary>
        public static BrainGraphBuilder Replace(string path) => Replace<BotBrainGraph>(path);

        /// <summary>Like <see cref="Replace(string)"/> for any bot graph type, e.g. a brain part.</summary>
        public static BrainGraphBuilder Replace<TGraph>(string path) where TGraph : Graph, new()
        {
            var graph = GraphDatabase.LoadGraph<TGraph>(path);
            if (graph == null)
                return new BrainGraphBuilder(GraphDatabase.CreateGraph<TGraph>(path));
            foreach (var node in System.Linq.Enumerable.ToArray(graph.GetNodes()))
                graph.RemoveNode(node);
            foreach (var variable in System.Linq.Enumerable.ToArray(graph.GetVariables()))
                graph.RemoveVariable(variable, true);
            return new BrainGraphBuilder(graph);
        }

        /// <summary>A brain variable (a number difficulty profiles can change by name).</summary>
        public IVariable Variable(string name, float value) => Graph.CreateVariable(name, value, VariableKind.Local);

        /// <summary>A brain part's input or output (only in <c>.botbrainpart</c> graphs).</summary>
        public IVariable PartVariable(string name, float value, VariableKind kind) => Graph.CreateVariable(name, value, kind);

        /// <summary>Wires <paramref name="source"/> into a brain part's output variable.</summary>
        public void Output(IVariable output, IPort source)
        {
            var node = (INode)Graph.AddVariableNode(output, Vector2.zero);
            roots.Add(node);
            Graph.Connect(source, node.GetInputPort(0));
        }

        /// <summary>Drops <paramref name="part"/> into this graph; read its outputs with <see cref="PartOutput"/>.</summary>
        public INode Part(Graph part) => (INode)Graph.AddSubgraphNode(part, Vector2.zero);

        public static IPort PartOutput(INode partNode, string name)
        {
            foreach (var port in partNode.GetOutputPorts()) {
                if (port.DisplayName == name)
                    return port;
            }
            return null;
        }

        /// <summary>Sets one of a node's options (the fields shown on the node that aren't ports).</summary>
        public static void SetOption<T>(INode node, string option, T value) => node.GetNodeOptionByName(option)?.TrySetValue(value);

        /// <summary>A node reading <paramref name="variable"/>; returns its output.</summary>
        public IPort Read(IVariable variable) => Read(variable, Vector2.zero);

        public IPort Read(IVariable variable, Vector2 position) => ((INode)Graph.AddVariableNode(variable, position)).GetOutputPort(0);

        public ActionNode Action(string typeId, string name = null, float weight = 1f, float minCommit = 0f) =>
            Action(typeId, Vector2.zero, name, weight, minCommit);

        public ActionNode Action(string typeId, Vector2 position, string name = null, float weight = 1f, float minCommit = 0f)
        {
            var node = new ActionNode();
            roots.Add(node);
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
        public IPort Input(string typeId, params (string Port, float Value)[] settings) => Input(typeId, Vector2.zero, settings);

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
        public IPort Formula(string expression, params (string Name, IPort Source)[] inputs) => Formula(expression, Vector2.zero, inputs);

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

        /// <summary>
        /// Tidies the graph: actions (or a part's outputs) stacked in one column in the order they were added, each with
        /// the nodes feeding it fanned out to its left. A node feeding several stays next to the first.
        /// </summary>
        public void Layout()
        {
            var placed = new HashSet<INode>();
            var cursors = new List<float>();
            float y = 0f;
            foreach (var root in roots) {
                root.Position = new Vector2(0f, y);
                placed.Add(root);
                cursors.Clear();
                float bottom = y + EstimateHeight(root);
                foreach (var port in FeedingPorts(root))
                    Place(port.FirstConnectedPort.GetNode(), 1, y, cursors, placed, ref bottom);
                y = bottom + Gap;
            }
        }

        private static void Place(INode node, int depth, float top, List<float> cursors, HashSet<INode> placed, ref float bottom)
        {
            if (node == null || !placed.Add(node))
                return;
            while (cursors.Count <= depth)
                cursors.Add(top);
            node.Position = new Vector2(-depth * ColumnWidth, cursors[depth]);
            cursors[depth] += EstimateHeight(node) + 20f;
            bottom = Mathf.Max(bottom, cursors[depth]);
            foreach (var port in node.GetInputPorts()) {
                if (port.IsConnected)
                    Place(port.FirstConnectedPort.GetNode(), depth + 1, cursors[depth] - EstimateHeight(node) - 20f, cursors, placed, ref bottom);
            }
        }

        private static IEnumerable<IPort> FeedingPorts(INode root)
        {
            foreach (var port in root.GetInputPorts()) {
                if (port.IsConnected)
                    yield return port;
            }
            if (root is not ActionNode action)
                yield break;
            foreach (var block in action.BlockNodes) {
                foreach (var port in block.GetInputPorts()) {
                    if (port.IsConnected)
                        yield return port;
                }
            }
        }

        private static float EstimateHeight(INode node)
        {
            int ports = 0;
            foreach (var _ in node.GetInputPorts())
                ports++;
            if (node is not ActionNode action)
                return NodeBaseHeight + ports * PortHeight;
            int considerations = 0;
            foreach (var _ in action.BlockNodes)
                considerations++;
            return ActionBaseHeight + ports * PortHeight + considerations * ConsiderationHeight;
        }

        public void Save() => GraphDatabase.SaveGraph(Graph);
    }
}
