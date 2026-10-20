using System;
using Unity.GraphToolkit.Editor;

namespace CQC.Game.AI.Utility.Editor
{
    /// <summary>
    /// A scored option. Stack Input and Precondition blocks inside it; wire its Score into one or more Brains,
    /// optionally through math nodes.
    /// </summary>
    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("Utility", null, "Utility")]
    public sealed class UtilityNode : ContextNode
    {
        public const string NameOption = "Name";
        public const string WeightPort = "Weight";
        public const string CombinerPort = "Combiner";
        public const string ScorePort = "Score";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<string>(NameOption).WithDefaultValue("Utility").Delayed().Build();
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            context.AddInputPort<CombinerLink>(CombinerPort)
                .WithTooltip("Optional. Defaults to Multiply (compensated).").Build();
            context.AddInputPort<float>(WeightPort).WithDefaultValue(1f)
                .WithTooltip("Multiplies the combined score.").Build();
            context.AddOutputPort<float>(ScorePort).WithCapacity(PortCapacity.Multi).Build();
        }

        public string UtilityName => GraphValues.ReadOption(this, NameOption, "Utility");
    }

    /// <summary>A decision layer (Movement, Shoot, Plan…). Picks one winner from the scores wired into it.</summary>
    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("Brain", null, "Brain")]
    public sealed class BrainNode : Node
    {
        public const string IdPort = "Brain Id";
        public const string OptionsPort = "Options";
        public const string SelectorPort = "Selector";
        public const string MomentumPort = "Momentum";
        public const string MinimumScorePort = "Minimum Score";
        public const string TickIntervalPort = "Tick Interval";

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            context.AddInputPort<UtilityBrainId>(IdPort).WithTooltip("Identity shared with code (Movement, Shoot…).").Build();
            context.AddInputPort<float>(OptionsPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("Utility scores, directly or through math nodes. Each wire is one option.").Build();
            context.AddInputPort<SelectorLink>(SelectorPort).WithTooltip("Optional. Defaults to Highest Score.").Build();
            context.AddInputPort<float>(MomentumPort).WithDefaultValue(0.1f)
                .WithTooltip("Current winner's score x (1 + momentum); stops flip-flopping.").Build();
            context.AddInputPort<float>(MinimumScorePort).WithDefaultValue(0.01f)
                .WithTooltip("Options below this never win.").Build();
            context.AddInputPort<float>(TickIntervalPort).WithDefaultValue(0f)
                .WithTooltip("Seconds between evaluations; 0 = every frame. Agents can override.").Build();
        }
    }

    /// <summary>
    /// Base for generated Input blocks: one per <see cref="UtilityValueProviderAttribute"/> type. The provider's
    /// serialized fields become ports, followed by the input's normalisation, curve and weight.
    /// </summary>
    [Serializable]
    public abstract class ValueInputBlock : BlockNode
    {
        public const string FieldPrefix = "provider.";
        public const string ModePort = "Mode";
        public const string MinPort = "Min";
        public const string MaxPort = "Max";
        public const string CurvePort = "Curve";
        public const string Clamp01Port = "Clamp 0..1";
        public const string WeightPort = "Weight";

        /// <summary>Assembly-qualified name of the provider type this block creates.</summary>
        public abstract string ProviderTypeName { get; }

        public Type ProviderType => GraphValues.ResolveType(ProviderTypeName);

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            GraphValues.DefineFieldPorts(context, ProviderType, FieldPrefix);
            context.AddInputPort<UtilityInputMode>(ModePort).WithDefaultValue(UtilityInputMode.Normalised)
                .WithTooltip("Raw: value as is. Normalised: remap Min..Max to 0..1. Curve: normalise then apply the Curve.")
                .Build();
            context.AddInputPort<float>(MinPort).WithDefaultValue(0f).Build();
            context.AddInputPort<float>(MaxPort).WithDefaultValue(1f).Build();
            context.AddInputPort<CurveLink>(CurvePort).WithTooltip("Used when Mode is Curve.").Build();
            context.AddInputPort<bool>(Clamp01Port).WithDefaultValue(true).Build();
            context.AddInputPort<float>(WeightPort).WithDefaultValue(1f)
                .WithTooltip("Importance to the combiner; 0 ignores this input.").Build();
        }
    }

    /// <summary>Base for generated Precondition blocks: one per <see cref="UtilityPreconditionAttribute"/> type.</summary>
    [Serializable]
    public abstract class PreconditionBlock : BlockNode
    {
        public const string FieldPrefix = "condition.";
        public const string NegatePort = "Negate";

        public abstract string ConditionTypeName { get; }

        public Type ConditionType => GraphValues.ResolveType(ConditionTypeName);

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            GraphValues.DefineFieldPorts(context, ConditionType, FieldPrefix);
            context.AddInputPort<bool>(NegatePort).WithDefaultValue(false).WithTooltip("Pass when NOT met.").Build();
        }
    }

    /// <summary>
    /// Base for generated strategy nodes (curves, combiners, selectors): settings as ports, one typed output.
    /// </summary>
    [Serializable]
    public abstract class StrategyNode : Node
    {
        public const string FieldPrefix = "field.";
        public const string OutputPort = "Out";

        public abstract string StrategyTypeName { get; }
        protected abstract Type LinkType { get; }

        public Type StrategyType => GraphValues.ResolveType(StrategyTypeName);

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            GraphValues.DefineFieldPorts(context, StrategyType, FieldPrefix);
            context.AddOutputPort(OutputPort).WithDataType(LinkType).WithCapacity(PortCapacity.Multi).Build();
        }

        public object CreateStrategy() => GraphValues.CreateFromPorts(this, StrategyType, FieldPrefix);
    }

    [Serializable]
    public abstract class CurveNode : StrategyNode
    {
        protected override Type LinkType => typeof(CurveLink);
    }

    [Serializable]
    public abstract class CombinerNode : StrategyNode
    {
        protected override Type LinkType => typeof(CombinerLink);
    }

    [Serializable]
    public abstract class SelectorNode : StrategyNode
    {
        protected override Type LinkType => typeof(SelectorLink);
    }
}
