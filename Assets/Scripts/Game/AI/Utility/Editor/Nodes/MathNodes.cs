using System;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.AI.Utility.Editor
{
    /// <summary>
    /// Base for score math between a Utility and a Brain. Input "A" carries the option's identity: following A back
    /// must reach exactly one Utility. Other inputs are modifiers (constants, variables or other utilities' scores).
    /// </summary>
    [Serializable]
    public abstract class MathNode : Node
    {
        public const string APort = "A";
        public const string OutputPort = "Out";

        public abstract ScoreOpCode OpCode { get; }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            context.AddInputPort<float>(APort).WithDefaultValue(0f).Build();
            DefineExtraPorts(context);
            context.AddOutputPort<float>(OutputPort).WithCapacity(PortCapacity.Multi).Build();
        }

        protected virtual void DefineExtraPorts(IPortDefinitionContext context) { }

        /// <summary>Ports pushed after A, in order, before the op runs. Unary nodes have none.</summary>
        public virtual string[] OperandPorts => Array.Empty<string>();
    }

    /// <summary>Two-input math: Out = A op B. B defaults to the identity value for the op.</summary>
    [Serializable]
    public abstract class BinaryMathNode : MathNode
    {
        public const string BPort = "B";
        [NoAutoStaticsCleanup] private static readonly string[] s_Operands = { BPort };

        protected abstract float DefaultB { get; }

        protected override void DefineExtraPorts(IPortDefinitionContext context) =>
            context.AddInputPort<float>(BPort).WithDefaultValue(DefaultB).Build();

        public override string[] OperandPorts => s_Operands;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Add")]
    public sealed class AddNode : BinaryMathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Add;
        protected override float DefaultB => 0f;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Subtract")]
    public sealed class SubtractNode : BinaryMathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Subtract;
        protected override float DefaultB => 0f;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Multiply")]
    public sealed class MultiplyNode : BinaryMathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Multiply;
        protected override float DefaultB => 1f;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Divide")]
    public sealed class DivideNode : BinaryMathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Divide;
        protected override float DefaultB => 1f;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Min")]
    public sealed class MinNode : BinaryMathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Min;
        protected override float DefaultB => 1f;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Max")]
    public sealed class MaxNode : BinaryMathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Max;
        protected override float DefaultB => 0f;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Power")]
    public sealed class PowerNode : BinaryMathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Power;
        protected override float DefaultB => 1f;
    }

    /// <summary>Out = 1 - A. The usual "invert a 0..1 score".</summary>
    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Invert (1 - x)")]
    public sealed class InvertNode : MathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Invert;
    }

    /// <summary>Out = -A.</summary>
    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Negate (-x)")]
    public sealed class NegateNode : MathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Negate;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Clamp 0..1")]
    public sealed class Clamp01Node : MathNode
    {
        public override ScoreOpCode OpCode => ScoreOpCode.Clamp01;
    }

    /// <summary>Remaps A from [From Min, From Max] to [To Min, To Max] (unclamped).</summary>
    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Remap")]
    public sealed class RemapNode : MathNode
    {
        public const string FromMinPort = "From Min";
        public const string FromMaxPort = "From Max";
        public const string ToMinPort = "To Min";
        public const string ToMaxPort = "To Max";

        public override ScoreOpCode OpCode => ScoreOpCode.Remap;

        protected override void DefineExtraPorts(IPortDefinitionContext context)
        {
            context.AddInputPort<float>(FromMinPort).WithDefaultValue(0f).Build();
            context.AddInputPort<float>(FromMaxPort).WithDefaultValue(1f).Build();
            context.AddInputPort<float>(ToMinPort).WithDefaultValue(0f).Build();
            context.AddInputPort<float>(ToMaxPort).WithDefaultValue(1f).Build();
        }
    }

    /// <summary>Applies a wired curve node to A.</summary>
    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Math", null, "Curve")]
    public sealed class CurveMathNode : MathNode
    {
        public const string CurvePort = "Curve";

        public override ScoreOpCode OpCode => ScoreOpCode.Curve;

        protected override void DefineExtraPorts(IPortDefinitionContext context) =>
            context.AddInputPort<CurveLink>(CurvePort).Build();
    }
}
