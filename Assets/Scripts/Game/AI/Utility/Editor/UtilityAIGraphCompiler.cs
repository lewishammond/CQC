using System.Collections.Generic;
using Unity.GraphToolkit.Editor;

namespace CQC.Game.AI.Utility.Editor
{
    /// <summary>
    /// Turns a <see cref="UtilityAIGraph"/> into runtime data and validates it. Shared by the importer and by the
    /// graph's live validation, so what the editor flags is exactly what fails to import.
    /// </summary>
    public static class UtilityAIGraphCompiler
    {
        private const int MaxChainDepth = 64;

        public interface IReport
        {
            void Warning(string message, object context);
            void Error(string message, object context);
        }

        public sealed class Result
        {
            public readonly List<IUtility> Utilities = new();
            public readonly List<BrainDefinition> Brains = new();
            public int ErrorCount;
        }

        public static Result Compile(UtilityAIGraph graph, IReport report)
        {
            var result = new Result();
            var reporter = new CountingReport(report, result);
            var utilityIndex = new Dictionary<UtilityNode, int>();

            foreach (INode node in graph.GetNodes())
            {
                if (node is UtilityNode utilityNode)
                {
                    utilityIndex[utilityNode] = result.Utilities.Count;
                    result.Utilities.Add(CompileUtility(utilityNode, reporter));
                }
            }

            var seenIds = new Dictionary<UtilityBrainId, BrainNode>();
            foreach (INode node in graph.GetNodes())
            {
                if (node is BrainNode brainNode)
                {
                    BrainDefinition brain = CompileBrain(brainNode, utilityIndex, reporter);
                    if (brain.Id != null)
                    {
                        if (seenIds.ContainsKey(brain.Id))
                            reporter.Error($"Two Brain nodes use the id '{brain.Id.name}'.", brainNode);
                        else
                            seenIds[brain.Id] = brainNode;
                    }
                    result.Brains.Add(brain);
                }
            }

            foreach (KeyValuePair<UtilityNode, int> entry in utilityIndex)
            {
                IPort score = entry.Key.GetOutputPortByName(UtilityNode.ScorePort);
                if (score == null || !score.IsConnected)
                    reporter.Warning($"Utility '{entry.Key.UtilityName}' is not wired to any Brain.", entry.Key);
            }

            return result;
        }

        private static GraphUtility CompileUtility(UtilityNode node, IReport report)
        {
            var inputs = new List<UtilityInput>();
            var preconditions = new List<UtilityPreconditionEntry>();

            foreach (BlockNode block in node.BlockNodes)
            {
                switch (block)
                {
                    case ValueInputBlock inputBlock:
                        inputs.Add(CompileInput(inputBlock, report));
                        break;
                    case PreconditionBlock conditionBlock:
                        var condition = GraphValues.CreateFromPorts(conditionBlock, conditionBlock.ConditionType,
                            PreconditionBlock.FieldPrefix) as IPrecondition;
                        if (condition == null)
                            report.Error($"Precondition type '{conditionBlock.ConditionTypeName}' is missing.", conditionBlock);
                        bool negate = GraphValues.Read(conditionBlock.GetInputPortByName(PreconditionBlock.NegatePort), false);
                        preconditions.Add(new UtilityPreconditionEntry(condition, negate));
                        break;
                }
            }

            var combiner = ReadStrategy<IScoreCombiner>(node.GetInputPortByName(UtilityNode.CombinerPort));
            float weight = GraphValues.Read(node.GetInputPortByName(UtilityNode.WeightPort), 1f);
            return new GraphUtility(node.UtilityName, inputs, preconditions, combiner, weight);
        }

        private static UtilityInput CompileInput(ValueInputBlock block, IReport report)
        {
            var provider = GraphValues.CreateFromPorts(block, block.ProviderType, ValueInputBlock.FieldPrefix)
                as IUtilityValueProvider;
            if (provider == null)
                report.Error($"Value provider type '{block.ProviderTypeName}' is missing.", block);

            var mode = GraphValues.Read(block.GetInputPortByName(ValueInputBlock.ModePort), UtilityInputMode.Normalised);
            float min = GraphValues.Read(block.GetInputPortByName(ValueInputBlock.MinPort), 0f);
            float max = GraphValues.Read(block.GetInputPortByName(ValueInputBlock.MaxPort), 1f);
            var curve = ReadStrategy<IResponseCurve>(block.GetInputPortByName(ValueInputBlock.CurvePort));
            bool clamp = GraphValues.Read(block.GetInputPortByName(ValueInputBlock.Clamp01Port), true);
            float weight = GraphValues.Read(block.GetInputPortByName(ValueInputBlock.WeightPort), 1f);

            if (mode != UtilityInputMode.Raw && max <= min)
                report.Warning("Input Max must be greater than Min.", block);
            if (mode == UtilityInputMode.Curve && curve == null)
                report.Warning("Input Mode is Curve but no curve is wired; the normalised value is used.", block);

            return new UtilityInput(provider, mode, min, max, curve, weight, clamp);
        }

        private static BrainDefinition CompileBrain(BrainNode node, Dictionary<UtilityNode, int> utilityIndex, IReport report)
        {
            var id = GraphValues.Read<UtilityBrainId>(node.GetInputPortByName(BrainNode.IdPort), null);
            if (id == null)
                report.Error("Brain has no Brain Id.", node);

            var options = new List<BrainOption>();
            IPort optionsPort = node.GetInputPortByName(BrainNode.OptionsPort);
            var sources = new List<IPort>();
            optionsPort?.GetConnectedPorts(sources);
            foreach (IPort source in sources)
            {
                BrainOption option = CompileOption(source, utilityIndex, report);
                if (option != null)
                    options.Add(option);
            }
            if (options.Count == 0)
                report.Warning("Brain has no options wired into it.", node);

            return new BrainDefinition(
                id,
                options,
                ReadStrategy<IUtilitySelector>(node.GetInputPortByName(BrainNode.SelectorPort)),
                GraphValues.Read(node.GetInputPortByName(BrainNode.MomentumPort), 0.1f),
                GraphValues.Read(node.GetInputPortByName(BrainNode.MinimumScorePort), 0.01f),
                GraphValues.Read(node.GetInputPortByName(BrainNode.TickIntervalPort), 0f));
        }

        /// <summary>
        /// One wire into a Brain: find the primary utility by following "A" inputs, then flatten the chain to postfix.
        /// </summary>
        private static BrainOption CompileOption(IPort source, Dictionary<UtilityNode, int> utilityIndex, IReport report)
        {
            INode root = source.GetNode();
            if (root is UtilityNode direct)
                return new BrainOption(utilityIndex[direct]);

            INode cursor = root;
            for (int depth = 0; cursor is MathNode math && depth < MaxChainDepth; depth++)
            {
                IPort a = math.GetInputPortByName(MathNode.APort);
                cursor = a != null && a.IsConnected ? a.FirstConnectedPort.GetNode() : null;
            }

            if (!(cursor is UtilityNode primary))
            {
                report.Error("A Brain option must trace back to a Utility through each math node's A input.", root);
                return null;
            }

            var ops = new List<ScoreOp>();
            var curves = new List<IResponseCurve>();
            int maxStack = 0;
            if (!Emit(source, utilityIndex, ops, curves, 0, ref maxStack, report))
                return null;
            if (maxStack > ScoreProgram.MaxStack)
            {
                report.Error($"Math chain is too deep (stack {maxStack} > {ScoreProgram.MaxStack}).", root);
                return null;
            }

            return new BrainOption(utilityIndex[primary], new ScoreProgram(ops.ToArray(), curves.ToArray()));
        }

        /// <summary>Emits the value produced at <paramref name="output"/>. Returns false on a cycle or bad node.</summary>
        private static bool Emit(IPort output, Dictionary<UtilityNode, int> utilityIndex, List<ScoreOp> ops,
            List<IResponseCurve> curves, int stack, ref int maxStack, IReport report, int depth = 0)
        {
            if (depth > MaxChainDepth)
            {
                report.Error("Math chain contains a cycle or is too long.", output.GetNode());
                return false;
            }

            INode node = output.GetNode();
            switch (node)
            {
                case UtilityNode utility:
                    ops.Add(ScoreOp.Utility(utilityIndex[utility]));
                    Track(stack + 1, ref maxStack);
                    return true;

                case MathNode math:
                    if (!EmitInput(math.GetInputPortByName(MathNode.APort), 0f, utilityIndex, ops, curves, stack,
                            ref maxStack, report, depth))
                        return false;
                    int pushed = 1;
                    foreach (string operand in math.OperandPorts)
                    {
                        if (!EmitInput(math.GetInputPortByName(operand), 0f, utilityIndex, ops, curves, stack + pushed,
                                ref maxStack, report, depth))
                            return false;
                        pushed++;
                    }
                    ops.Add(CreateOp(math, curves, report));
                    return true;

                case IConstantNode constant:
                    ops.Add(ScoreOp.Constant(constant.TryGetValue(out float value) ? value : 0f));
                    Track(stack + 1, ref maxStack);
                    return true;

                case IVariableNode variable:
                    float variableValue = 0f;
                    variable.Variable?.TryGetDefaultValue(out variableValue);
                    ops.Add(ScoreOp.Constant(variableValue));
                    Track(stack + 1, ref maxStack);
                    return true;

                default:
                    report.Error("Only Utility, math, constant and variable nodes can feed a Brain.", node);
                    return false;
            }
        }

        private static bool EmitInput(IPort input, float fallback, Dictionary<UtilityNode, int> utilityIndex,
            List<ScoreOp> ops, List<IResponseCurve> curves, int stack, ref int maxStack, IReport report, int depth)
        {
            if (input != null && input.IsConnected)
                return Emit(input.FirstConnectedPort, utilityIndex, ops, curves, stack, ref maxStack, report, depth + 1);

            ops.Add(ScoreOp.Constant(GraphValues.Read(input, fallback)));
            Track(stack + 1, ref maxStack);
            return true;
        }

        private static ScoreOp CreateOp(MathNode math, List<IResponseCurve> curves, IReport report)
        {
            switch (math)
            {
                case RemapNode remap:
                    return ScoreOp.Remap(
                        GraphValues.Read(remap.GetInputPortByName(RemapNode.FromMinPort), 0f),
                        GraphValues.Read(remap.GetInputPortByName(RemapNode.FromMaxPort), 1f),
                        GraphValues.Read(remap.GetInputPortByName(RemapNode.ToMinPort), 0f),
                        GraphValues.Read(remap.GetInputPortByName(RemapNode.ToMaxPort), 1f));
                case CurveMathNode curveNode:
                    var curve = ReadStrategy<IResponseCurve>(curveNode.GetInputPortByName(CurveMathNode.CurvePort));
                    if (curve == null)
                        report.Warning("Curve node has no curve wired; it passes the value through.", curveNode);
                    curves.Add(curve);
                    return ScoreOp.Curve(curves.Count - 1);
                default:
                    return ScoreOp.Op(math.OpCode);
            }
        }

        private static void Track(int depth, ref int maxStack)
        {
            if (depth > maxStack)
                maxStack = depth;
        }

        private static T ReadStrategy<T>(IPort port) where T : class
        {
            if (port == null || !port.IsConnected)
                return null;
            return (port.FirstConnectedPort.GetNode() as StrategyNode)?.CreateStrategy() as T;
        }

        private sealed class CountingReport : IReport
        {
            private readonly IReport m_Inner;
            private readonly Result m_Result;

            public CountingReport(IReport inner, Result result)
            {
                m_Inner = inner;
                m_Result = result;
            }

            public void Warning(string message, object context) => m_Inner?.Warning(message, context);

            public void Error(string message, object context)
            {
                m_Result.ErrorCount++;
                m_Inner?.Error(message, context);
            }
        }
    }
}
