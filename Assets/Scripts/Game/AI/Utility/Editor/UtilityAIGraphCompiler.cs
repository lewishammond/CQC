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
        }

        public static Result Compile(UtilityAIGraph graph, IReport report)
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
                if ((node is ValueNode || node is PreconditionNode) && !IsOutputWired(node))
                    report.Warning($"'{NodeName(node)}' isn't wired into a utility, so it does nothing.", node);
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
                if (!(source.GetNode() is ValueNode valueNode))
                    continue;
                UtilityInput input = valueNode.CreateInput();
                if (input.Provider == null)
                {
                    report.Error($"Value type '{valueNode.RuntimeTypeName}' is missing.", valueNode);
                    continue;
                }
                if (input.HasCurve && input.Curve.length == 1)
                    report.Warning("Curve has a single point, so every value gets the same score. Add a second point.", valueNode);
                else if (input.HasCurve && !CurveStaysInRange(input.Curve))
                    report.Warning("Curve goes outside 0..1 on the Y axis; scores must be 0..1 and will be clamped.", valueNode);
                inputs.Add(input);
                wiredTypes.Add(input.Provider.GetType());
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
            return utility;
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

            return new BrainDefinition(
                id,
                options,
                GraphValues.Read(node.GetInputPortByName(BrainNode.MomentumPort), 0.1f),
                GraphValues.Read(node.GetInputPortByName(BrainNode.MinimumScorePort), 0.01f),
                GraphValues.Read(node.GetInputPortByName(BrainNode.TickIntervalPort), 0f)) { NodeId = node.ID };
        }

        private static bool IsOutputWired(INode node)
        {
            IPort output = node.GetOutputPortByName(TypedNode.OutputPort);
            return output != null && output.IsConnected;
        }

        private static string NodeName(INode node)
        {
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
