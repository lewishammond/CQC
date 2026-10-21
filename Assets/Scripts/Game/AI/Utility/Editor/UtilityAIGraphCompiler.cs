using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace CQC.Game.AI.Utility.Editor
{
    /// <summary>
    /// Turns a <see cref="UtilityAIGraph"/> into runtime data and validates it. Shared by the importer and by the
    /// graph's live validation, so what the editor flags is exactly what fails to import.
    /// </summary>
    public static class UtilityAIGraphCompiler
    {
        public interface IReport
        {
            void Warning(string message, object context);
            void Error(string message, object context);
        }

        public sealed class Result
        {
            public readonly List<Utility> Utilities = new();
            public readonly List<BrainDefinition> Brains = new();

            /// <summary>The graph compiled again for each difficulty a By Difficulty node overrides.</summary>
            public readonly List<(UtilityDifficulty Difficulty, Result Graph)> Difficulties = new();
        }

        /// <summary>
        /// Compiles with every By Difficulty node at Default, then once more per difficulty they override. Problems are
        /// reported from the Default pass only.
        /// </summary>
        public static Result Compile(UtilityAIGraph graph, IReport report)
        {
            Result result = CompileFor(graph, null, report);
            foreach (UtilityDifficulty difficulty in OverriddenDifficulties(graph, report))
                result.Difficulties.Add((difficulty, CompileFor(graph, difficulty, SilentReport.Instance)));
            return result;
        }

        private static Result CompileFor(UtilityAIGraph graph, UtilityDifficulty difficulty, IReport report)
        {
            UtilityDifficulty previous = GraphValues.Difficulty;
            GraphValues.Difficulty = difficulty;
            try
            {
                return CompileGraph(graph, report);
            }
            finally
            {
                GraphValues.Difficulty = previous;
            }
        }

        /// <summary>Every difficulty listed on a By Difficulty node, in this graph or its subgraphs.</summary>
        private static List<UtilityDifficulty> OverriddenDifficulties(Graph graph, IReport report)
        {
            var difficulties = new List<UtilityDifficulty>();
            CollectDifficulties(graph, difficulties, new HashSet<Graph>(), report);
            return difficulties;
        }

        private static void CollectDifficulties(Graph graph, List<UtilityDifficulty> difficulties, HashSet<Graph> visited, IReport report)
        {
            if (graph == null || !visited.Add(graph))
                return;
            foreach (INode node in graph.GetNodes())
            {
                if (node is ISubgraphNode subgraphNode)
                    CollectDifficulties(subgraphNode.GetSubgraph(), difficulties, visited, report);
                if (!(node is ByDifficultyNode byDifficulty))
                    continue;

                var seen = new HashSet<UtilityDifficulty>();
                foreach (UtilityDifficulty difficulty in byDifficulty.Overrides)
                {
                    if (difficulty == null)
                        report.Warning("By Difficulty has an empty entry under Overrides; pick a difficulty or remove it.", node);
                    else if (!seen.Add(difficulty))
                        report.Warning($"By Difficulty lists '{difficulty.name}' twice under Overrides.", node);
                    else if (!difficulties.Contains(difficulty))
                        difficulties.Add(difficulty);
                }
            }
        }

        private sealed class SilentReport : IReport
        {
            public static readonly SilentReport Instance = new();

            public void Warning(string message, object context) { }
            public void Error(string message, object context) { }
        }

        private static Result CompileGraph(UtilityAIGraph graph, IReport report)
        {
            var result = new Result();
            var utilityIndex = new Dictionary<UtilityNode, int>();

            foreach (INode node in graph.GetNodes())
            {
                if (!(node is UtilityNode utilityNode))
                    continue;
                Utility utility = CompileUtility(utilityNode, report);
                if (utility == null)
                    continue;
                utilityIndex[utilityNode] = result.Utilities.Count;
                result.Utilities.Add(utility);

                if (!IsOutputWired(utilityNode))
                    report.Warning($"'{utilityNode.DisplayTitle}' is not wired to any Brain.", utilityNode);
            }

            foreach (INode node in graph.GetNodes())
            {
                if ((node is ValueNode || node is PreconditionNode || node is OperationNode || node is TargetSourceNode) && !IsOutputWired(node))
                    report.Warning($"'{NodeName(node)}' isn't wired into a utility, so it does nothing.", node);
                else if (node is ByDifficultyNode && !IsOutputWired(node))
                    report.Warning("By Difficulty isn't wired into a setting, so it does nothing.", node);
            }

            var seenIds = new HashSet<UtilityBrainId>();
            foreach (INode node in graph.GetNodes())
            {
                if (!(node is BrainNode brainNode))
                    continue;
                BrainDefinition brain = CompileBrain(brainNode, utilityIndex, report);
                if (brain.Id != null && !seenIds.Add(brain.Id))
                    report.Error($"Two Brain nodes use the id '{brain.Id.name}'.", brainNode);
                result.Brains.Add(brain);
            }

            return result;
        }

        private static Utility CompileUtility(UtilityNode node, IReport report)
        {
            if (!(node.CreateRuntime() is Utility utility))
            {
                report.Error($"Utility type '{node.RuntimeTypeName}' is missing.", node);
                return null;
            }

            var inputs = new List<UtilityInput>();
            var wiredTypes = new List<Type>();
            foreach (IPort source in Sources(node, UtilityNode.InputsPort))
            {
                UtilityInput input = CompileInput(source, wiredTypes, new HashSet<INode>(), new List<INode>(), report);
                if (input != null)
                    inputs.Add(input);
            }
            CheckUsedInputs(node, utility.GetType(), wiredTypes, report);

            var requires = new List<IPrecondition>();
            var requireIds = new List<Hash128>();
            foreach (IPort source in Sources(node, UtilityNode.RequiresPort))
            {
                if (!(source.GetNode() is PreconditionNode preconditionNode))
                    continue;
                if (preconditionNode.CreateRuntime() is IPrecondition precondition)
                {
                    requires.Add(precondition);
                    requireIds.Add(preconditionNode.ID);
                }
                else
                    report.Error($"Precondition type '{preconditionNode.RuntimeTypeName}' is missing.", preconditionNode);
            }

            float weight = GraphValues.Read(node.GetInputPortByName(UtilityNode.WeightPort), 1f);
            if (weight < 0f)
            {
                report.Warning($"'{node.DisplayTitle}' Weight is {weight}; it must not be negative and will be treated as 0.", node);
                weight = 0f;
            }
            var action = GraphValues.Read<UtilityActionId>(node.GetInputPortByName(UtilityNode.ActionPort), null);
            if (action == null)
                report.Warning($"'{node.DisplayTitle}' has no Action, so game code can't act on it when it wins.", node);
            utility.Configure(node.DisplayTitle, inputs, requires, weight, action);
            utility.SetNodeIds(node.ID, requireIds);
            List<IPort> targetSources = Sources(node, UtilityNode.ForEachPort);
            if (targetSources.Count > 0 && targetSources[0].GetNode() is TargetSourceNode targetNode)
            {
                if (targetNode.CreateRuntime() is IUtilityTargetSource source)
                    utility.SetTargets(source, targetNode.ID);
                else
                    report.Error($"Targets type '{targetNode.RuntimeTypeName}' is missing.", targetNode);
            }
            CheckTargetReaders(node, utility.Targets != null, wiredTypes, requires, report);
            float commit = GraphValues.Read(node.GetInputPortByName(UtilityNode.CommitTimePort), 0f);
            float cooldown = GraphValues.Read(node.GetInputPortByName(UtilityNode.CooldownPort), 0f);
            if (commit < 0f || cooldown < 0f)
                report.Warning($"'{node.DisplayTitle}' Commit Time and Cooldown must not be negative; treated as 0.", node);
            utility.SetTiming(commit, cooldown);
            return utility;
        }

        /// <summary>
        /// "Per target" Values and Preconditions only make sense under For Each, and For Each only makes sense with at
        /// least one of them: otherwise every target scores the same.
        /// </summary>
        private static void CheckTargetReaders(UtilityNode node, bool hasForEach, List<Type> wiredTypes,
            List<IPrecondition> requires, IReport report)
        {
            var readers = new List<string>();
            foreach (Type type in wiredTypes)
            {
                if (typeof(IReadsTarget).IsAssignableFrom(type))
                    readers.Add(Title(type));
            }
            foreach (IPrecondition precondition in requires)
            {
                if (precondition is IReadsTarget)
                    readers.Add(Title(precondition.GetType()));
            }

            if (!hasForEach && readers.Count > 0)
                report.Warning($"'{node.DisplayTitle}' has per-target nodes ({string.Join(", ", readers)}) but no For Each, " +
                               "so they only see the target this brain picked last time, or none. Wire a Targets node into For Each.", node);
            else if (hasForEach && readers.Count == 0)
                report.Warning($"'{node.DisplayTitle}' has For Each, but none of its Values or Preconditions are per target, " +
                               "so every target scores the same. Wire in a per-target node (TargetValue / TargetPrecondition).", node);
        }

        private static string Title(Type type) =>
            type.GetCustomAttribute<UtilityGraphTypeAttribute>()?.Title(type.Name) ?? type.Name;

        /// <summary>
        /// Follows a wire back to what feeds it: a Value, an Operation, or a subgraph (in through its output, and back
        /// out through its inputs). <paramref name="subgraphs"/> holds the subgraph nodes we are inside, innermost last.
        /// </summary>
        private static UtilityInput CompileInput(IPort sourcePort, List<Type> wiredTypes, HashSet<INode> path,
            List<INode> subgraphs, IReport report)
        {
            INode source = sourcePort.GetNode();
            if (source is ISubgraphNode subgraphNode)
                return CompileSubgraphOutput(source, subgraphNode, sourcePort, wiredTypes, path, subgraphs, report);
            if (source is IVariableNode variableNode)
                return CompileSubgraphInput(variableNode, wiredTypes, path, subgraphs, report);

            if (source is OperationNode operation)
            {
                if (!path.Add(operation))
                {
                    report.Error($"'{operation.Kind}' feeds back into itself.", operation);
                    return null;
                }
                var children = new List<UtilityInput>();
                foreach (IPort child in Sources(operation, OperationNode.InputsPort))
                {
                    UtilityInput input = CompileInput(child, wiredTypes, path, subgraphs, report);
                    if (input != null)
                        children.Add(input);
                }
                path.Remove(operation);
                if (children.Count == 0)
                    report.Warning($"'{operation.Kind}' has no inputs, so it always scores 0.", operation);
                return new UtilityInput(new ScoreOperation(operation.Kind, children)) { NodeId = operation.ID };
            }

            if (!(source is ValueNode valueNode))
                return null;
            UtilityInput value = valueNode.CreateInput();
            if (value.Provider == null)
            {
                report.Error($"Value type '{valueNode.RuntimeTypeName}' is missing.", valueNode);
                return null;
            }
            if (value.HasCurve && value.Curve.length == 1)
                report.Warning("Curve has a single point, so every value gets the same score. Add a second point.", valueNode);
            else if (value.HasCurve && !CurveStaysInRange(value.Curve))
                report.Warning("Curve goes outside 0..1 on the Y axis; scores must be 0..1 and will be clamped.", valueNode);
            wiredTypes.Add(value.Provider.GetType());
            return value;
        }

        /// <summary>Into a subgraph: compiles whatever is wired into the output variable behind <paramref name="port"/>.</summary>
        private static UtilityInput CompileSubgraphOutput(INode node, ISubgraphNode subgraphNode, IPort port,
            List<Type> wiredTypes, HashSet<INode> path, List<INode> subgraphs, IReport report)
        {
            Graph subgraph = subgraphNode.GetSubgraph();
            IVariable output = subgraph != null ? FindVariable(subgraph, port.Name) : null;
            if (output == null)
            {
                report.Error("Subgraph is missing, or no longer has this output.", node);
                return null;
            }
            if (!path.Add(node))
            {
                report.Error("Subgraph contains itself.", node);
                return null;
            }

            subgraphs.Add(node);
            UtilityInput result = null;
            var outputNodes = new List<IVariableNode>();
            output.GetNodes(outputNodes);
            foreach (IVariableNode outputNode in outputNodes)
            {
                IPort feed = outputNode.InputPortCount > 0 ? outputNode.GetInputPort(0).FirstConnectedPort : null;
                if (feed == null)
                    continue;
                result = CompileInput(feed, wiredTypes, path, subgraphs, report);
                break;
            }
            subgraphs.RemoveAt(subgraphs.Count - 1);
            path.Remove(node);

            if (result == null)
                report.Warning($"Subgraph output '{output.Name}' has nothing wired into it, so it is ignored.", node);
            return result;
        }

        /// <summary>Out of a subgraph: an input variable continues from whatever feeds that input on the subgraph node.</summary>
        private static UtilityInput CompileSubgraphInput(IVariableNode node, List<Type> wiredTypes, HashSet<INode> path,
            List<INode> subgraphs, IReport report)
        {
            if (node.Variable == null || node.Variable.VariableKind != VariableKind.Input || subgraphs.Count == 0)
                return null;
            INode outer = subgraphs[subgraphs.Count - 1];
            IPort feed = outer.GetInputPortByName(node.Variable.ID.ToString())?.FirstConnectedPort;
            if (feed == null)
            {
                report.Warning($"Subgraph input '{node.Variable.Name}' has nothing wired into it, so it is ignored.", outer);
                return null;
            }

            subgraphs.RemoveAt(subgraphs.Count - 1);
            UtilityInput result = CompileInput(feed, wiredTypes, path, subgraphs, report);
            subgraphs.Add(outer);
            return result;
        }

        /// <summary>Subgraph node ports are named after their variable's id.</summary>
        private static IVariable FindVariable(Graph graph, string portName)
        {
            foreach (IVariable variable in graph.GetVariables())
            {
                if (variable.ID.ToString() == portName)
                    return variable;
            }
            return null;
        }

        /// <summary>Warns for each <see cref="UtilityUsesInputsAttribute"/> type that has no matching Value wired in.</summary>
        private static void CheckUsedInputs(UtilityNode node, Type utilityType, List<Type> wiredTypes, IReport report)
        {
            var uses = utilityType.GetCustomAttribute<UtilityUsesInputsAttribute>();
            if (uses == null)
                return;
            foreach (Type wanted in uses.Types)
            {
                if (wanted == null || wiredTypes.Exists(wanted.IsAssignableFrom))
                    continue;
                string title = wanted.GetCustomAttribute<UtilityValueProviderAttribute>()?.Title(wanted.Name) ?? wanted.Name;
                report.Warning($"'{node.DisplayTitle}' reads {title} but no {title} node is wired into its Inputs.", node);
            }
        }

        private static BrainDefinition CompileBrain(BrainNode node, Dictionary<UtilityNode, int> utilityIndex, IReport report)
        {
            var id = GraphValues.Read<UtilityBrainId>(node.GetInputPortByName(BrainNode.IdPort), null);
            if (id == null)
                report.Error("Brain has no Brain Id.", node);

            var options = new List<int>();
            foreach (IPort source in Sources(node, BrainNode.OptionsPort))
            {
                if (source.GetNode() is UtilityNode utility && utilityIndex.TryGetValue(utility, out int index))
                    options.Add(index);
            }
            if (options.Count == 0)
                report.Warning("Brain has no utilities wired into it.", node);

            float variety = GraphValues.Read(node.GetInputPortByName(BrainNode.VarietyPort), 0f);
            if (variety < 0f || variety > 1f)
                report.Warning($"Variety is {variety}; it must be 0..1 and will be clamped.", node);

            return new BrainDefinition(
                id,
                options,
                GraphValues.Read(node.GetInputPortByName(BrainNode.MomentumPort), 0.1f),
                GraphValues.Read(node.GetInputPortByName(BrainNode.MinimumScorePort), 0.01f),
                GraphValues.Read(node.GetInputPortByName(BrainNode.TickIntervalPort), 0f),
                variety) { NodeId = node.ID };
        }

        private static bool IsOutputWired(INode node)
        {
            IPort output = node.GetOutputPortByName(TypedNode.OutputPort);
            return output != null && output.IsConnected;
        }

        private static string NodeName(INode node)
        {
            if (node is OperationNode operation)
                return operation.Kind.ToString();
            Type runtime = (node as TypedNode)?.RuntimeType;
            return runtime?.GetCustomAttribute<UtilityGraphTypeAttribute>()?.Title(runtime.Name) ?? node.GetType().Name;
        }

        /// <summary>Samples the curve across its keys, so tangent overshoot between keys is caught too.</summary>
        private static bool CurveStaysInRange(AnimationCurve curve)
        {
            const int Samples = 64;
            float start = curve[0].time;
            float end = curve[curve.length - 1].time;
            for (int i = 0; i <= Samples; i++)
            {
                float value = curve.Evaluate(Mathf.Lerp(start, end, i / (float)Samples));
                if (value < -0.001f || value > 1.001f)
                    return false;
            }
            return true;
        }

        private static List<IPort> Sources(INode node, string portName)
        {
            var sources = new List<IPort>();
            node.GetInputPortByName(portName)?.GetConnectedPorts(sources);
            return sources;
        }
    }
}
