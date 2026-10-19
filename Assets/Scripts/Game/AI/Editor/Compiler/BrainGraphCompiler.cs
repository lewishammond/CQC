using System;
using System.Collections.Generic;
using CQC.Game.Ship;
using CQC.Game.Ship.Editor;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.AI.Editor
{
    /// <summary>Where compile problems go: the graph window (while editing) or the import log.</summary>
    internal interface IBrainDiagnostics
    {
        void Error(string message, INode node);
        void Warning(string message, INode node);
    }

    /// <summary>
    /// Turns a brain graph into a <see cref="BotBrain"/>: walks every action node, follows the wires back from each
    /// consideration and port, and flattens formulas, curves, variables and brain parts into the brain's programs.
    /// </summary>
    internal sealed class BrainGraphCompiler
    {
        private sealed class Scope
        {
            public Graph Graph;
            public ISubgraphNode Node;
            public Scope Parent;
            public string Key;
        }

        private readonly IBrainDiagnostics log;
        private readonly BotBrainBuilder builder = new();
        private readonly Dictionary<string, BrainValue> values = new(StringComparer.Ordinal);
        private readonly HashSet<string> visiting = new(StringComparer.Ordinal);
        private readonly List<Graph> parts = new();
        private ActionNode currentAction;
        private BotTypeInfo currentActionInfo;

        private BrainGraphCompiler(IBrainDiagnostics log)
        {
            this.log = log;
        }

        public bool HasErrors { get; private set; }

        /// <summary>Brain parts the graph uses (the importer re-imports when they change).</summary>
        public IReadOnlyList<Graph> Parts => parts;

        /// <summary>Compiles <paramref name="graph"/>; returns null when it has errors.</summary>
        public static BotBrain Compile(BotBrainGraph graph, IBrainDiagnostics log, out IReadOnlyList<Graph> parts)
        {
            var compiler = new BrainGraphCompiler(log);
            var brain = compiler.Run(graph);
            parts = compiler.Parts;
            return brain;
        }

        /// <summary>Checks a graph while it's being edited, reporting problems on the nodes.</summary>
        public static void Validate(BotBrainGraph graph, GraphLogger logger)
        {
            var brain = new BrainGraphCompiler(new LoggerDiagnostics(logger)).Run(graph);
            if (brain != null)
                UnityEngine.Object.DestroyImmediate(brain);
        }

        public static void ValidatePart(BotBrainPartGraph graph, GraphLogger logger)
        {
            var log = new LoggerDiagnostics(logger);
            foreach (var node in graph.GetNodes()) {
                if (node is ActionNode)
                    log.Error("Actions can't go in a brain part; parts only work out values. Put actions in the brain itself.", node);
                else
                    CheckNode(node, log);
            }
        }

        private BotBrain Run(BotBrainGraph graph)
        {
            var root = new Scope { Graph = graph, Key = "" };
            foreach (var variable in graph.GetVariables()) {
                if (variable.VariableKind == VariableKind.Local)
                    builder.Parameter(variable.Name, DefaultOf(variable));
            }

            int actionCount = 0;
            foreach (var node in graph.GetNodes()) {
                if (node is ActionNode action) {
                    CompileAction(action, root);
                    actionCount++;
                } else {
                    CheckNode(node, log);
                }
            }
            if (actionCount == 0)
                log.Warning("This brain has no actions yet: right-click → Add Action, or drag an Action node in.", null);

            if (HasErrors)
                return null;
            try {
                return builder.Build();
            } catch (BotBrainBuildException exception) {
                Error(exception.Message, null);
                return null;
            }
        }

        private static void CheckNode(INode node, IBrainDiagnostics log)
        {
            switch (node) {
                case InputNode input when input.Info == null:
                    log.Warning(string.IsNullOrEmpty(input.TypeId)
                        ? "Pick which input this is from the dropdown on the node."
                        : $"There's no input called '{input.TypeId}' any more (was its class renamed or deleted?).", node);
                    break;
                case FormulaNode formula:
                    var diagnostics = new List<FormulaDiagnostic>();
                    Formula.Compile(formula.Source, diagnostics);
                    foreach (var diagnostic in diagnostics)
                        log.Error($"Formula: {diagnostic}", node);
                    break;
            }
        }

        private void CompileAction(ActionNode node, Scope scope)
        {
            var info = node.Info;
            if (info == null) {
                Error(string.IsNullOrEmpty(node.TypeId)
                    ? "Pick what this action does from the dropdown on the node."
                    : $"There's no action called '{node.TypeId}' any more (was its class renamed or deleted?).", node);
                return;
            }

            currentAction = node;
            currentActionInfo = info;
            try {
                var behaviour = (BotAction)Configure(node, info, scope);
                var action = builder.Action(node.DisplayName, info.Channel, info.Targets, behaviour)
                    .Weight(ValueOfInput(node.GetInputPortByName(ActionNode.WeightPort), scope, 1f))
                    .Momentum(ValueOfInput(node.GetInputPortByName(ActionNode.MomentumPort), scope, 0.25f))
                    .MinCommitTime(Mathf.Max(0f, node.GetOption(ActionNode.MinCommitOption, 0f)))
                    .NodeId(node.ID.ToString());
                if (info.Targets == TargetKind.Point)
                    action.PointKind(node.GetOption(ActionNode.PointKindOption, string.Empty));

                int index = 0;
                foreach (var block in node.BlockNodes) {
                    if (block is not ConsiderationNode consideration)
                        continue;
                    index++;
                    var port = consideration.GetInputPortByName(ConsiderationNode.ValuePort);
                    if (port == null || !port.IsConnected) {
                        Warning("Nothing is plugged into this consideration's Value, so it always reads 0 and vetoes the action.", consideration);
                    }
                    var curve = CurveOptions.Read(consideration, out var custom);
                    string name = consideration.GetOption(ConsiderationNode.NameOption, string.Empty);
                    if (string.IsNullOrWhiteSpace(name))
                        name = port != null && port.IsConnected ? DescribeSource(port.FirstConnectedPort) : $"Consideration {index}";
                    action.Consider(name, port != null ? ValueOfInput(port, scope, 0f) : 0f, curve, custom,
                        consideration.ID.ToString());
                }
            } finally {
                currentAction = null;
                currentActionInfo = null;
            }
        }

        /// <summary>Makes the node's input or action object, with its options and ports filled in.</summary>
        private object Configure(INode node, BotTypeInfo info, Scope scope)
        {
            object instance = info.CreateInstance();
            foreach (var field in info.Fields) {
                if (field.IsPort) {
                    var port = node.GetInputPortByName(field.Name);
                    var value = port != null ? ValueOfInput(port, scope, (float)field.DefaultValue) : (float)field.DefaultValue;
                    field.Field.SetValue(instance, builder.Bind(value));
                    continue;
                }
                if (field.Field.FieldType == typeof(ShipButton)) {
                    string text = node.GetOption(field.Name, (string)field.DefaultValue);
                    if (ShipButtonNames.TryParse(text, out var button))
                        field.Field.SetValue(instance, button);
                    else
                        Error($"'{text}' isn't a ship button. Use a number (e.g. 2) or a name like '{field.DefaultValue}'.", node);
                    continue;
                }
                var option = node.GetNodeOptionByName(field.Name);
                if (option != null && TryGetBoxed(option, field.Field.FieldType, out object optionValue))
                    field.Field.SetValue(instance, optionValue);
            }
            return instance;
        }

        private static bool TryGetBoxed(INodeOption option, Type type, out object value)
        {
            var arguments = new object[] { null };
            bool found = (bool)TryGetValueMethod.MakeGenericMethod(type).Invoke(option, arguments);
            value = arguments[0];
            if (type == typeof(string))
                value ??= string.Empty;
            return found && value != null;
        }

        [NoAutoStaticsCleanup]
        private static readonly System.Reflection.MethodInfo TryGetValueMethod = typeof(INodeOption).GetMethod(nameof(INodeOption.TryGetValue));

        private BrainValue ValueOfInput(IPort input, Scope scope, float fallback)
        {
            if (input == null)
                return fallback;
            if (!input.IsConnected)
                return input.GetNumber(fallback);
            // A wire to a port that no longer exists (e.g. a brain part lost that output) reads as unwired.
            var source = input.FirstConnectedPort;
            return source?.GetNode() != null ? ValueOf(source, scope) : input.GetNumber(fallback);
        }

        private BrainValue ValueOf(IPort output, Scope scope)
        {
            var node = output.GetNode();
            string key = $"{scope.Key}/{node.ID}/{output.Name}";
            if (values.TryGetValue(key, out var cached))
                return cached;
            if (!visiting.Add(key)) {
                Error("These nodes are wired in a loop, so the value never settles. Break the loop.", node);
                return 0f;
            }
            try {
                var value = Evaluate(node, output, scope);
                values[key] = value;
                return value;
            } finally {
                visiting.Remove(key);
            }
        }

        private BrainValue Evaluate(INode node, IPort output, Scope scope)
        {
            switch (node) {
                case InputNode input: {
                    var info = input.Info;
                    if (info == null) {
                        Error("This input hasn't been picked (use the dropdown on the node).", node);
                        return 0f;
                    }
                    CheckScope(info, node);
                    return builder.Input((BotInput)Configure(input, info, scope));
                }
                case FormulaNode formula: {
                    var diagnostics = new List<FormulaDiagnostic>();
                    var compiled = Formula.Compile(formula.Source, diagnostics);
                    if (compiled == null) {
                        foreach (var diagnostic in diagnostics)
                            Error($"Formula: {diagnostic}", node);
                        return 0f;
                    }
                    var slots = new BrainValue[compiled.Inputs.Length];
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = ValueOfInput(formula.GetInputPortByName(compiled.Inputs[i]), scope, 0f);
                    return builder.FromFormula(compiled, slots);
                }
                case CurveNode curveNode: {
                    var curve = CurveOptions.Read(curveNode, out var custom);
                    return builder.Curve(ValueOfInput(curveNode.GetInputPortByName(CurveNode.InputPort), scope, 0f), curve, custom);
                }
                case IConstantNode constant:
                    return ConstantOf(constant);
                case IVariableNode variableNode:
                    return VariableValue(variableNode, scope);
                case ISubgraphNode subgraphNode:
                    return PartOutput(subgraphNode, output, scope);
                default:
                    Error($"'{node.Title}' can't be used as a value here.", node);
                    return 0f;
            }
        }

        private void CheckScope(BotTypeInfo input, INode node)
        {
            if (currentActionInfo == null)
                return;
            var targets = currentActionInfo.Targets;
            bool fits = input.Scope switch {
                InputScope.Ship => targets is TargetKind.Ship or TargetKind.CurrentTarget,
                InputScope.Point => targets == TargetKind.Point,
                InputScope.AnyTarget => targets != TargetKind.None,
                _ => true,
            };
            if (!fits) {
                Warning($"'{input.Title}' reads the target being scored, but '{currentAction.DisplayName}' " +
                        $"has {(targets == TargetKind.None ? "no target" : "a different kind of target")}, so it will read a default value.", node);
            }
        }

        private static BrainValue ConstantOf(IConstantNode constant)
        {
            if (constant.TryGetValue(out float f)) return f;
            if (constant.TryGetValue(out int i)) return i;
            if (constant.TryGetValue(out bool b)) return b ? 1f : 0f;
            return 0f;
        }

        private BrainValue VariableValue(IVariableNode node, Scope scope)
        {
            var variable = node.Variable;
            if (variable == null)
                return 0f;
            if (variable.VariableKind == VariableKind.Input) {
                if (scope.Node == null)
                    return DefaultOf(variable);
                // A brain part's input: whatever is plugged into that port on the node using the part.
                var port = PartPort(scope.Node.GetInputPorts(), variable);
                return ValueOfInput(port, scope.Parent, DefaultOf(variable));
            }
            // Variables of the brain itself are tunable by difficulty; a part's own variables are plain numbers.
            return scope.Parent == null ? builder.Parameter(variable.Name, DefaultOf(variable)) : DefaultOf(variable);
        }

        private BrainValue PartOutput(ISubgraphNode node, IPort output, Scope scope)
        {
            var part = node.GetSubgraph();
            if (part == null) {
                Error("This brain part is missing (was the file deleted?).", node);
                return 0f;
            }
            if (!parts.Contains(part))
                parts.Add(part);

            for (var outer = scope; outer != null; outer = outer.Parent) {
                if (outer.Graph == part) {
                    Error($"Brain part '{part.Name}' uses itself.", node);
                    return 0f;
                }
            }

            var inner = new Scope { Graph = part, Node = node, Parent = scope, Key = $"{scope.Key}/{node.ID}" };
            foreach (var candidate in part.GetNodes()) {
                if (candidate is IVariableNode variableNode && variableNode.Variable != null &&
                    variableNode.Variable.VariableKind == VariableKind.Output && IsPortFor(output, variableNode.Variable)) {
                    var input = candidate.GetInputPort(0);
                    if (input != null && input.IsConnected)
                        return ValueOf(input.FirstConnectedPort, inner);
                    return DefaultOf(variableNode.Variable);
                }
            }
            Error($"Brain part '{part.Name}' has no output called '{output.DisplayName}' any more.", node);
            return 0f;
        }

        /// <summary>A brain-part node's ports are named after the part's variable ids (the display name is the variable name).</summary>
        private static bool IsPortFor(IPort port, IVariable variable) =>
            port.Name == variable.ID.ToString() || port.DisplayName == variable.Name;

        private static IPort PartPort(IEnumerable<IPort> ports, IVariable variable)
        {
            foreach (var port in ports) {
                if (IsPortFor(port, variable))
                    return port;
            }
            return null;
        }

        private static float DefaultOf(IVariable variable)
        {
            if (variable.TryGetDefaultValue(out float f)) return f;
            if (variable.TryGetDefaultValue(out int i)) return i;
            if (variable.TryGetDefaultValue(out bool b)) return b ? 1f : 0f;
            return 0f;
        }

        private static string DescribeSource(IPort output)
        {
            var node = output.GetNode();
            return node switch {
                IVariableNode variable when variable.Variable != null => variable.Variable.Name,
                _ => string.IsNullOrEmpty(node.Title) ? output.Name : node.Title,
            };
        }

        private void Error(string message, INode node)
        {
            HasErrors = true;
            log.Error(message, node);
        }

        private void Warning(string message, INode node) => log.Warning(message, node);

        private sealed class LoggerDiagnostics : IBrainDiagnostics
        {
            private readonly GraphLogger logger;

            public LoggerDiagnostics(GraphLogger logger)
            {
                this.logger = logger;
            }

            public void Error(string message, INode node) => logger.LogError(message, node);
            public void Warning(string message, INode node) => logger.LogWarning(message, node);
        }
    }
}
