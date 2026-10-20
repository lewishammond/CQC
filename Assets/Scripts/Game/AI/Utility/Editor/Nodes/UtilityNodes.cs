using System;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace CQC.Game.AI.Utility.Editor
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
        public const string CurveOption = "Curve";

        protected override Type OutputType => typeof(ValueLink);

        protected override Color Accent => UtilityAIGraphStyles.Value;
        protected override string OutputLabel => "Score";

        /// <summary>False for <c>UseCurve = false</c> types; generated.</summary>
        public virtual bool HasCurve => true;

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            if (!HasCurve)
                return;
            context.AddOption<AnimationCurve>(CurveOption).WithDefaultValue(UtilityInput.DefaultCurve())
                .WithTooltip("X: the raw value. Y: how much this value makes the utility want to win (0 = never, 1 = fully). " +
                             "The default line passes 0..1 values through.").Build();
        }

        public AnimationCurve Curve => GraphValues.ReadOption<AnimationCurve>(this, CurveOption, null) ?? UtilityInput.DefaultCurve();

        /// <summary>Replaces the curve's keys. Copies in place: Graph Toolkit options reject a new curve instance.</summary>
        public void SetCurve(AnimationCurve curve)
        {
            AnimationCurve stored = GraphValues.ReadOption<AnimationCurve>(this, CurveOption, null);
            if (stored != null)
                stored.keys = curve.keys;
        }

        public UtilityInput CreateInput() =>
            new UtilityInput(CreateRuntime() as IUtilityValueProvider, HasCurve ? new AnimationCurve(Curve.keys) : null);
    }

    /// <summary>Base for generated Precondition nodes, one per <see cref="UtilityPreconditionAttribute"/> type.</summary>
    [Serializable]
    public abstract class PreconditionNode : TypedNode
    {
        protected override Type OutputType => typeof(RequireLink);

        protected override Color Accent => UtilityAIGraphStyles.Precondition;
        protected override string OutputLabel => "Pass";
    }

    /// <summary>
    /// Base for generated Utility nodes, one per <see cref="UtilityAttribute"/> class (Flee, Attack…). Wire Value nodes
    /// into Inputs, Precondition nodes into Requires, and Out into one or more Brains.
    /// </summary>
    [Serializable]
    public abstract class UtilityNode : TypedNode
    {
        public const string InputsPort = "Inputs";
        public const string RequiresPort = "Requires";
        public const string WeightPort = "Weight";

        /// <summary>Node title; also the utility's name at runtime. Generated from the attribute path.</summary>
        public abstract string DisplayTitle { get; }

        protected override Type OutputType => typeof(UtilityLink);

        protected override Color Accent => UtilityAIGraphStyles.Utility;
        protected override string OutputLabel => "Score";

        protected override void DefineInputs(IPortDefinitionContext context)
        {
            context.AddInputPort<ValueLink>(InputsPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("Value nodes. Their scores are multiplied, so any input at 0 stops this option.").Build();
            context.AddInputPort<RequireLink>(RequiresPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("Precondition nodes. All must pass or this option scores 0.").Build();
            context.AddInputPort<float>(WeightPort).WithDefaultValue(1f)
                .WithTooltip("Multiplies the score. Above 1 favours this option over others, below 1 makes it a fallback.").Build();
        }
    }

    /// <summary>A decision layer (Movement, Shoot, Plan…). The highest-scoring utility wired into it wins.</summary>
    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("Brain", UtilityAIGraphStyles.BrainIcon, "Brain")]
    public sealed class BrainNode : Node
    {
        public const string IdPort = "Brain Id";
        public const string OptionsPort = "Options";
        public const string MomentumPort = "Momentum";
        public const string MinimumScorePort = "Minimum Score";
        public const string TickIntervalPort = "Tick Interval";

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
