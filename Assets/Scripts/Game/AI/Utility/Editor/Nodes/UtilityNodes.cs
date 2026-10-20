using System;
using System.Globalization;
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
            new UtilityInput(CreateRuntime() as IUtilityValueProvider, HasCurve ? new AnimationCurve(Curve.keys) : null) { NodeId = ID };

        /// <summary>Header subtitle summarising the curve, e.g. "0–50 · falling".</summary>
        public void RefreshHeader()
        {
            string subtitle = HasCurve ? Describe(Curve) : "as is";
            if (Subtitle != subtitle)
                Subtitle = subtitle;
        }

        /// <summary>The curve's X range and shape: rising, falling, peak at X, dip at X or flat.</summary>
        public static string Describe(AnimationCurve curve)
        {
            if (curve == null || curve.length == 0)
                return "as is";
            float start = curve[0].time;
            float end = curve[curve.length - 1].time;
            string range = $"{Number(start)}–{Number(end)}";
            if (curve.length == 1 || end <= start)
                return $"{range} · flat";

            const int Samples = 32;
            const float Tolerance = 0.05f;
            float first = curve.Evaluate(start);
            float last = curve.Evaluate(end);
            float min = first, max = first, minAt = start, maxAt = start;
            for (int i = 1; i <= Samples; i++)
            {
                float x = Mathf.Lerp(start, end, i / (float)Samples);
                float y = curve.Evaluate(x);
                if (y > max) { max = y; maxAt = x; }
                if (y < min) { min = y; minAt = x; }
            }

            string shape;
            if (max - min < Tolerance)
                shape = "flat";
            else if (max > first + Tolerance && max > last + Tolerance)
                shape = $"peak at {Number(maxAt)}";
            else if (min < first - Tolerance && min < last - Tolerance)
                shape = $"dip at {Number(minAt)}";
            else
                shape = last > first ? "rising" : "falling";
            return $"{range} · {shape}";
        }

        private static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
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
    /// into Inputs, Precondition nodes into Requires, and Out into one or more Brains. Action names what game code
    /// does when it wins.
    /// </summary>
    [Serializable]
    public abstract class UtilityNode : TypedNode
    {
        public const string ActionPort = "Action";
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
            context.AddInputPort<UtilityActionId>(ActionPort)
                .WithTooltip("What the agent does when this wins. Game code handles the action; several utilities can share one.").Build();
            context.AddInputPort<ValueLink>(InputsPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("Value nodes. Their scores are multiplied, so any input at 0 stops this option.").Build();
            context.AddInputPort<RequireLink>(RequiresPort).WithCapacity(PortCapacity.Multi)
                .WithTooltip("Precondition nodes. All must pass or this option scores 0.").Build();
            context.AddInputPort<float>(WeightPort).WithDefaultValue(1f)
                .WithTooltip("Multiplies the score. Above 1 favours this option over others, below 1 makes it a fallback.").Build();
        }

        /// <summary>Header subtitle: the action, plus the weight when it isn't 1, e.g. "→ Flee · ×0.2".</summary>
        public void RefreshHeader()
        {
            var action = GraphValues.Read<UtilityActionId>(GetInputPortByName(ActionPort), null);
            float weight = GraphValues.Read(GetInputPortByName(WeightPort), 1f);
            string subtitle = action != null ? "→ " + action.name : "no action";
            if (!Mathf.Approximately(weight, 1f))
                subtitle += " · ×" + weight.ToString("0.##", CultureInfo.InvariantCulture);
            if (Subtitle != subtitle)
                Subtitle = subtitle;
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
