using System;
using System.Globalization;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using UnityEngine;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Curves;
using CQC.Game.AI.Utility.Editor.Authoring;
using CQC.Game.AI.Utility.Editor.Curves;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Scoring;

namespace CQC.Game.AI.Utility.Editor.Nodes
{
    /// <summary>
    /// Base for generated nodes that create a runtime object: the object's serialized fields become input ports, so
    /// its settings are edited on the node.
    /// </summary>
    [Serializable]
    public abstract class TypedNode : Node
    {
        public const string FieldPrefix = "field_";
        public const string OutputPort = "Out";

        /// <summary>Assembly-qualified name of the runtime type; generated.</summary>
        public abstract string RuntimeTypeName { get; }

        public Type RuntimeType => GraphValues.ResolveType(RuntimeTypeName);

        /// <summary>The runtime type's title from its attribute path, e.g. "Enemy Ships".</summary>
        public string KindTitle
        {
            get
            {
                Type type = RuntimeType;
                return type?.GetCustomAttribute<UtilityGraphTypeAttribute>()?.Title(type.Name) ?? type?.Name ?? GetType().Name;
            }
        }

        /// <summary>True for <see cref="TargetValue{T}"/> and <see cref="TargetPrecondition{T}"/> types.</summary>
        public bool ReadsTarget => typeof(IReadsTarget).IsAssignableFrom(RuntimeType);

        /// <summary>Subtitle prefix for nodes that read the target being scored.</summary>
        public const string PerTargetLabel = "per target";

        protected abstract Type OutputType { get; }

        /// <summary>Header accent colour for this node kind.</summary>
        protected abstract Color Accent { get; }

        /// <summary>Label of the output port.</summary>
        protected abstract string OutputLabel { get; }

        /// <summary>Header tooltip, from the runtime attribute; generated.</summary>
        public virtual string RuntimeTooltip => null;

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            DefaultColor = Accent;
            if (!string.IsNullOrEmpty(RuntimeTooltip))
                Tooltip = RuntimeTooltip;
            DefineInputs(context);
            GraphValues.DefineFieldPorts(context, RuntimeType, FieldPrefix);
            context.AddOutputPort(OutputPort).WithDataType(OutputType).WithDisplayName(OutputLabel)
                .WithCapacity(PortCapacity.Multi).Build();
        }

        protected virtual void DefineInputs(IPortDefinitionContext context) { }

        /// <summary>A new runtime object with the node's settings; null if its type no longer exists.</summary>
        public object CreateRuntime() => GraphValues.CreateFromPorts(this, RuntimeType, FieldPrefix);
    }

    /// <summary>
    /// Base for generated Value nodes, one per <see cref="UtilityValueProviderAttribute"/> type. The Curve turns the
    /// raw value (X) into a 0..1 score (Y); types with <c>UseCurve = false</c> have no curve and pass the value through.
    /// </summary>
    [Serializable]
    public abstract class ValueNode : TypedNode
    {
        public const string CurveOption = "Response Curve";

        protected override Type OutputType => ReadsTarget ? typeof(PerTargetValueLink) : typeof(ValueLink);

        protected override Color Accent => ReadsTarget ? UtilityAIGraphStyles.PerTarget : UtilityAIGraphStyles.Value;
        protected override string OutputLabel => "Score";

        /// <summary>False for <c>UseCurve = false</c> types; generated.</summary>
        public virtual bool HasCurve => true;

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            if (!HasCurve)
                return;
            context.AddOption<ResponseCurveSlot>(CurveOption).WithDefaultValue(new ResponseCurveSlot(DefaultCurve()))
                .WithTooltip("X: the raw value. Y: how much this value makes the utility want to win (0 = never, 1 = fully). " +
                             "The default line passes 0..1 values through.").Build();
        }

        public IResponseCurve Curve => GraphValues.ReadOption<ResponseCurveSlot>(this, CurveOption, null)?.Curve ?? DefaultCurve();

        private UtilityValueProviderAttribute ValueAttribute => RuntimeType?.GetCustomAttribute<UtilityValueProviderAttribute>();

        /// <summary>Unit of the raw value from the Value class's attribute, e.g. "m/s"; null if none.</summary>
        public string Unit => ValueAttribute?.Unit;

        /// <summary>Label for the curve's X axis: the node title and unit, e.g. "Speed (m/s)".</summary>
        public string AxisLabel
        {
            get
            {
                string title = ValueAttribute?.Title(RuntimeType.Name) ?? "Value";
                return string.IsNullOrEmpty(Unit) ? title : $"{title} ({Unit})";
            }
        }

        /// <summary>A rising line over the attribute's Min..Max.</summary>
        public IResponseCurve DefaultCurve()
        {
            UtilityValueProviderAttribute attribute = ValueAttribute;
            return attribute != null ? ResponseCurves.Default(attribute.Min, attribute.Max) : ResponseCurves.Default();
        }

        /// <summary>Replaces the node's curve with a copy of <paramref name="curve"/>.</summary>
        public void SetCurve(IResponseCurve curve)
        {
            INodeOption option = GetNodeOptionByName(CurveOption);
            option?.TrySetValue(new ResponseCurveSlot(curve.Clone()));
        }

        public UtilityInput CreateInput() =>
            new UtilityInput(CreateRuntime() as IUtilityValueProvider, HasCurve ? Curve.Clone() : null) { NodeId = ID };

        /// <summary>Header subtitle summarising the curve, e.g. "per target · 0–50 · falling".</summary>
        public void RefreshHeader()
        {
            string subtitle = HasCurve ? Curve.Describe(Unit) : "as is";
            GraphValues.ReadOption<ResponseCurveSlot>(this, CurveOption, null)?.SetNodeInfo(AxisLabel, Unit, ID);
            ValueNodeRegistry.Register(this);
            if (ReadsTarget)
                subtitle = PerTargetLabel + " · " + subtitle;
            if (Subtitle != subtitle)
                Subtitle = subtitle;
        }
    }

    /// <summary>Base for generated Precondition nodes, one per <see cref="UtilityPreconditionAttribute"/> type.</summary>
    [Serializable]
    public abstract class PreconditionNode : TypedNode
    {
        protected override Type OutputType => ReadsTarget ? typeof(PerTargetRequireLink) : typeof(RequireLink);

        protected override Color Accent => ReadsTarget ? UtilityAIGraphStyles.PerTarget : UtilityAIGraphStyles.Precondition;
        protected override string OutputLabel => "Pass";

        /// <summary>Subtitle "per target" for <see cref="TargetPrecondition{T}"/> types, otherwise none.</summary>
        public void RefreshHeader()
        {
            string subtitle = ReadsTarget ? PerTargetLabel : string.Empty;
            if (Subtitle != subtitle)
                Subtitle = subtitle;
        }
    }

    /// <summary>
    /// Base for generated Targets nodes, one per <see cref="UtilityTargetSourceAttribute"/> type (Enemy Ships…). Wired
    /// into a Utility's For Each, the utility is scored once per target and picks the best.
    /// </summary>
    [Serializable]
    public abstract class TargetSourceNode : TypedNode
    {
        protected override Type OutputType => typeof(TargetLink);

        protected override Color Accent => UtilityAIGraphStyles.Targets;
        protected override string OutputLabel => "Targets";
    }

    /// <summary>
    /// Base for Utility nodes: the built-in <see cref="GenericUtilityNode"/>, plus one generated node per
    /// <see cref="UtilityAttribute"/> class for utilities that override behaviour. Wire Value nodes into Inputs,
    /// Precondition nodes into Requires, and Out into one or more Brains. Action names what game code does when it
    /// wins; Name titles the node.
    /// </summary>
    [Serializable]
    public abstract class UtilityNode : TypedNode
    {
        public const string NameOption = "Name";
        public const string FoldInputsOption = "Fold Inputs";
        public const string ActionPort = "Action";
        public const string ForEachPort = "For Each";
        public const string InputsPort = "Inputs";
        public const string RequiresPort = "Requires";
        public const string WeightPort = "Weight";
        public const string CommitTimePort = "Commit Time";
        public const string CooldownPort = "Cooldown";

        /// <summary>Title used while Name is empty. Generated from the attribute path.</summary>
        public abstract string DefaultTitle { get; }

        /// <summary>Node title and the utility's name at runtime: Name, or <see cref="DefaultTitle"/> when it's empty.</summary>
        public string DisplayTitle
        {
            get
            {
                string name = GraphValues.ReadOption<string>(this, NameOption, null);
                return string.IsNullOrWhiteSpace(name) ? DefaultTitle : name.Trim();
            }
        }

        /// <summary>Sets the Name option; false if the node has no such option.</summary>
        public bool SetName(string name) => GetNodeOptionByName(NameOption)?.TrySetValue(name) ?? false;

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<string>(NameOption).WithDefaultValue(string.Empty)
                .WithTooltip("The node's title, and the utility's name in the debugger (e.g. \"Flee: hurt\").").Build();
            context.AddOption<bool>(FoldInputsOption).WithDefaultValue(false).ShowInInspectorOnly()
                .WithTooltip("Hides the nodes wired into this utility (and their wires) to tidy the graph. Nodes that also " +
                             "feed something else stay visible. Also on the node's right-click menu.").Build();
        }

        /// <summary>Sets the Fold Inputs option; false if the node has no such option.</summary>
        public bool SetFolded(bool folded) => GetNodeOptionByName(FoldInputsOption)?.TrySetValue(folded) ?? false;

        protected override Type OutputType => typeof(UtilityLink);

        protected override Color Accent => UtilityAIGraphStyles.Utility;
        protected override string OutputLabel => "Score";

        protected override void DefineInputs(IPortDefinitionContext context)
        {
            context.AddInputPort<UtilityActionId>(ActionPort)
                .WithTooltip("What the agent does when this wins. Game code handles the action; several utilities can share one.").Build();
            context.AddInputPort<TargetLink>(ForEachPort)
                .WithTooltip("Optional Targets node. This utility is scored once per target and the best target wins with it.").Build();
            context.AddInputPort<ValueLink>(InputsPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("Value nodes. Their scores are multiplied, so any input at 0 stops this option.").Build();
            context.AddInputPort<RequireLink>(RequiresPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("Precondition nodes. All must pass or this option scores 0.").Build();
            context.AddInputPort<float>(WeightPort).WithDefaultValue(1f)
                .WithTooltip("Multiplies the score. Above 1 favours this option over others, below 1 makes it a fallback.").Build();
            context.AddInputPort<float>(CommitTimePort).WithDefaultValue(0f)
                .WithTooltip("Seconds this keeps winning once it wins, even if something else scores higher (unless it drops to 0). 0 = off.").Build();
            context.AddInputPort<float>(CooldownPort).WithDefaultValue(0f)
                .WithTooltip("Seconds after this stops winning before it can win again. 0 = off.").Build();
        }

        /// <summary>Title from Name; subtitle: the action, plus the weight when it isn't 1, e.g. "→ Flee · ×0.2".</summary>
        public void RefreshHeader()
        {
            string title = DisplayTitle;
            if (Title != title)
                Title = title;

            var action = GraphValues.Read<UtilityActionId>(GetInputPortByName(ActionPort), null);
            float weight = GraphValues.Read(GetInputPortByName(WeightPort), 1f);
            string subtitle = action != null ? "→ " + action.name : "no action";
            var targets = new System.Collections.Generic.List<IPort>();
            GetInputPortByName(ForEachPort)?.GetConnectedPorts(targets);
            if (targets.Count > 0 && targets[0].GetNode() is TargetSourceNode source)
                subtitle += " · each " + source.KindTitle;
            if (!Mathf.Approximately(weight, 1f))
                subtitle += " · ×" + weight.ToString("0.##", CultureInfo.InvariantCulture);
            float commit = GraphValues.Read(GetInputPortByName(CommitTimePort), 0f);
            float cooldown = GraphValues.Read(GetInputPortByName(CooldownPort), 0f);
            if (commit > 0f)
                subtitle += " · commit " + commit.ToString("0.##", CultureInfo.InvariantCulture) + "s";
            if (cooldown > 0f)
                subtitle += " · cooldown " + cooldown.ToString("0.##", CultureInfo.InvariantCulture) + "s";
            if (InputFolding.IsFolded(this))
            {
                var folded = new System.Collections.Generic.HashSet<INode>();
                InputFolding.CollectFolded(this, folded);
                subtitle += $" · {folded.Count} inputs folded";
            }
            if (Subtitle != subtitle)
                Subtitle = subtitle;
        }
    }

    /// <summary>
    /// Merges the scores wired into Inputs into one score (Min, Max or Mean). Its output is a Value, so it feeds a
    /// utility's Inputs or another operation.
    /// </summary>
    [Serializable]
    public abstract class OperationNode : Node
    {
        public const string InputsPort = "Inputs";

        public abstract ScoreOperationKind Kind { get; }
        protected abstract string Description { get; }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            DefaultColor = UtilityAIGraphStyles.Operation;
            Tooltip = Description;
            context.AddInputPort<ValueLink>(InputsPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("Value or operation nodes to merge.").Build();
            context.AddOutputPort(TypedNode.OutputPort).WithDataType(typeof(ValueLink)).WithDisplayName("Score")
                .WithCapacity(PortCapacity.Multi).Build();
        }
    }

    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("Operations", UtilityAIGraphStyles.OperationIcon, "Min")]
    public sealed class MinNode : OperationNode
    {
        public override ScoreOperationKind Kind => ScoreOperationKind.Min;
        protected override string Description => "The lowest input score: every input must be high (AND).";
    }

    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("Operations", UtilityAIGraphStyles.OperationIcon, "Max")]
    public sealed class MaxNode : OperationNode
    {
        public override ScoreOperationKind Kind => ScoreOperationKind.Max;
        protected override string Description => "The highest input score: any one input is enough (OR).";
    }

    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("Operations", UtilityAIGraphStyles.OperationIcon, "Mean")]
    public sealed class MeanNode : OperationNode
    {
        public override ScoreOperationKind Kind => ScoreOperationKind.Mean;
        protected override string Description => "The average input score: inputs trade off against each other.";
    }

    /// <summary>
    /// A plain utility, named on the node. Use it for most options; write a <see cref="Utility"/> subclass with
    /// <see cref="UtilityAttribute"/> only to override <c>CanRun</c> or <c>Combine</c>.
    /// </summary>
    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("", UtilityAIGraphStyles.UtilityIcon, "Utility")]
    public sealed class GenericUtilityNode : UtilityNode
    {
        public override string RuntimeTypeName => typeof(GenericUtility).AssemblyQualifiedName;
        public override string RuntimeTooltip => "One option a brain can pick. Name it, set its Action, wire Values into Inputs.";
        public override string DefaultTitle => "Utility";
    }

    /// <summary>A decision layer (Movement, Shoot, Plan…). The highest-scoring utility wired into it wins.</summary>
    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("", UtilityAIGraphStyles.BrainIcon, "Brain")]
    public sealed class BrainNode : Node
    {
        public const string IdPort = "Brain Id";
        public const string OptionsPort = "Options";
        public const string MomentumPort = "Momentum";
        public const string MinimumScorePort = "Minimum Score";
        public const string TickIntervalPort = "Tick Interval";
        public const string VarietyPort = "Variety";
        public const string LayerMergePort = "Layer Merge";

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            DefaultColor = UtilityAIGraphStyles.Brain;
            Tooltip = "Picks the highest-scoring utility wired into Options.";
            context.AddInputPort<UtilityBrainId>(IdPort).WithTooltip("Identity shared with code (Movement, Shoot…).").Build();
            context.AddInputPort<UtilityLink>(OptionsPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("The utilities this brain chooses between. Highest score wins.").Build();
            context.AddInputPort<float>(MomentumPort).WithDefaultValue(0.1f)
                .WithTooltip("Current winner's score x (1 + momentum); stops flip-flopping.").Build();
            context.AddInputPort<float>(MinimumScorePort).WithDefaultValue(0.01f)
                .WithTooltip("Options below this never win.").Build();
            context.AddInputPort<float>(TickIntervalPort).WithDefaultValue(0f)
                .WithTooltip("Seconds between evaluations; 0 = every frame. Agents can override.").Build();
            context.AddInputPort<float>(VarietyPort).WithDefaultValue(0f)
                .WithTooltip("0 = always the best option. 0.1 = any option within 10% of the best may be picked at random, " +
                             "so agents look less robotic. 0..1.").Build();
            context.AddInputPort<BrainMergeMode>(LayerMergePort).WithDefaultValue(BrainMergeMode.Add)
                .WithTooltip("Only matters when this graph is a game-mode layer. Add = these options compete with the core " +
                             "brain's. Replace = the core brain's options are dropped for this mode. The core brain's other " +
                             "settings (Momentum, Tick Interval…) always win.").Build();
        }

        /// <summary>Titles the node after its Brain Id ("Movement Brain") so several brains are easy to tell apart.</summary>
        public void RefreshTitle()
        {
            var id = GraphValues.Read<UtilityBrainId>(GetInputPortByName(IdPort), null);
            string title = id != null ? $"{id.name} Brain" : "Brain";
            if (Title != title)
                Title = title;
        }
    }
}
