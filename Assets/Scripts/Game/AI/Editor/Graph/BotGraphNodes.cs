using System;
using System.Collections.Generic;
using CQC.Game.UI.Palette;
using Unity.GraphToolkit.Editor;
using UnityEngine;

namespace CQC.Game.AI.Editor
{
    internal static class NodeOptionExtensions
    {
        public static T GetOption<T>(this INode node, string name, T fallback)
        {
            var option = node.GetNodeOptionByName(name);
            return option != null && option.TryGetValue(out T value) ? value : fallback;
        }

        /// <summary>The port's typed-in value as a number (whole numbers and true/false converted).</summary>
        public static float GetNumber(this IPort port, float fallback)
        {
            if (port.TryGetValue(out float number))
                return number;
            if (port.TryGetValue(out int whole))
                return whole;
            if (port.TryGetValue(out bool flag))
                return flag ? 1f : 0f;
            return fallback;
        }
    }

    /// <summary>
    /// A node backed by an input or action class (picked from the dropdown on the node, or the right-click menu). Its
    /// <see cref="BotParam"/> fields become ports and its other fields become options.
    /// </summary>
    [Serializable]
    internal abstract class BotTypedNode : Node
    {
        [SerializeField] private string typeId;

        public string TypeId => typeId;
        public BotTypeInfo Info => BotTypeLibrary.TryGet(typeId, out var info) ? info : null;
        public abstract bool IsAction { get; }

        public void SetType(string id)
        {
            typeId = id;
            DefineNode();
        }

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            var info = Info;
            ApplyHeader(this, info, IsAction ? "Action" : "Input");
            if (info != null)
                BotTypedPorts.DefineOptions(context, info);
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            var info = Info;
            if (info != null)
                BotTypedPorts.DefinePorts(context, info);
            context.AddOutputPort<float>(InputNodePorts.Value).WithTooltip("This input's value (usually 0..1).").Build();
        }

        internal static void ApplyHeader(Node node, BotTypeInfo info, string kind)
        {
            if (info == null) {
                node.Title = kind;
                node.Subtitle = "Pick one from the list ▾";
                node.Tooltip = $"Choose which {kind.ToLowerInvariant()} this is with the dropdown on the node.";
                return;
            }
            node.Title = info.Title;
            node.Tooltip = info.Description;
            node.Subtitle = info.IsAction ? ActionNode.DescribeTargets(info) : $"{info.Category} · {DescribeScope(info.Scope)}";
            node.DefaultColor = info.IsAction ? BotGraphColors.ForChannel(info.Channel) : BotGraphColors.Input;
        }

        private static string DescribeScope(InputScope scope) => scope switch {
            InputScope.Ship => "about the enemy being scored",
            InputScope.Point => "about the point being scored",
            InputScope.AnyTarget => "about the target being scored",
            _ => "about me",
        };
    }

    internal static class InputNodePorts
    {
        public const string Value = "Value";
    }

    internal static class BotTypedPorts
    {
        public static void DefineOptions(Node.IOptionDefinitionContext context, BotTypeInfo info)
        {
            foreach (var field in info.Options) {
                context.AddOption(field.Name, field.OptionType)
                    .WithDisplayName(field.DisplayName)
                    .WithTooltip(field.Tooltip)
                    .WithDefaultValue(field.DefaultValue)
                    .Delayed()
                    .Build();
            }
        }

        public static void DefinePorts(Node.IPortDefinitionContext context, BotTypeInfo info)
        {
            foreach (var field in info.Ports) {
                context.AddInputPort<float>(field.Name)
                    .WithDisplayName(field.DisplayName)
                    .WithTooltip(field.Tooltip)
                    .WithDefaultValue((float)field.DefaultValue)
                    .Delayed()
                    .Build();
            }
        }
    }

    /// <summary>Reads something about the world or the bot, e.g. "My Health" or "Distance".</summary>
    [Serializable]
    [Node("Inputs")]
    internal sealed class InputNode : BotTypedNode
    {
        public override bool IsAction => false;
    }

    /// <summary>
    /// Something the bot can do. Its considerations (the blocks inside) score how good an idea it is right now;
    /// the best-scoring action in each channel runs.
    /// </summary>
    [Serializable]
    [Node("Actions")]
    internal sealed class ActionNode : ContextNode
    {
        public const string NameOption = "Name";
        public const string MinCommitOption = "MinCommit";
        public const string PointKindOption = "PointKind";
        public const string WeightPort = "Weight";
        public const string MomentumPort = "Momentum";

        [SerializeField] private string typeId;

        public string TypeId => typeId;
        public BotTypeInfo Info => BotTypeLibrary.TryGet(typeId, out var info) ? info : null;

        public void SetType(string id)
        {
            typeId = id;
            DefineNode();
        }

        public string DisplayName
        {
            get
            {
                string name = this.GetOption(NameOption, string.Empty);
                return !string.IsNullOrWhiteSpace(name) ? name : Info?.Title ?? "Action";
            }
        }

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            var info = Info;
            BotTypedNode.ApplyHeader(this, info, "Action");
            context.AddOption<string>(NameOption).WithDisplayName("Name")
                .WithTooltip("Optional name shown in the AI Debugger, e.g. 'Chase when healthy'.").Delayed().Build();
            context.AddOption<float>(MinCommitOption).WithDisplayName("Stick With It (s)")
                .WithTooltip("Once picked, keep doing this for at least this many seconds (as long as it still scores above 0).")
                .WithDefaultValue(0f).Delayed().Build();
            if (info == null)
                return;
            if (info.Targets == TargetKind.Point) {
                context.AddOption<string>(PointKindOption).WithDisplayName("Point Kind")
                    .WithTooltip("Only consider points of interest of this kind (e.g. 'Patrol'). Empty = every point.")
                    .Delayed().Build();
            }
            BotTypedPorts.DefineOptions(context, info);
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            context.AddInputPort<float>(WeightPort).WithDisplayName("Weight")
                .WithTooltip("Multiplies the final score. Use it to make some actions more important than others (default 1).")
                .WithDefaultValue(1f).Delayed().Build();
            context.AddInputPort<float>(MomentumPort).WithDisplayName("Momentum")
                .WithTooltip("Bonus while already doing this (0.25 = +25%), so the bot doesn't flip-flop between close scores.")
                .WithDefaultValue(0.25f).Delayed().Build();
            var info = Info;
            if (info != null)
                BotTypedPorts.DefinePorts(context, info);
        }

        internal static string DescribeTargets(BotTypeInfo info) => info.Targets switch {
            TargetKind.Ship => $"{info.Channel} · scored for each enemy",
            TargetKind.Point => $"{info.Channel} · scored for each point",
            TargetKind.CurrentTarget => $"{info.Channel} · on my target",
            _ => info.Channel.ToString(),
        };
    }

    /// <summary>One reason for (or against) its action: a value turned into a 0..1 score by a response curve.</summary>
    [Serializable]
    [UseWithContext(typeof(ActionNode))]
    internal sealed class ConsiderationNode : BlockNode
    {
        public const string NameOption = "Name";
        public const string ValuePort = "Value";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            Title = "Consideration";
            Tooltip = "Scores the action from 0 (never) to 1 (great idea). All of an action's considerations are multiplied together, so any single 0 vetoes it.";
            context.AddOption<string>(NameOption).WithDisplayName("Name")
                .WithTooltip("What this checks, e.g. 'Enemy is close'. Shown in the AI Debugger.").Delayed().Build();
            CurveOptions.Define(context);
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            context.AddInputPort<float>(ValuePort).WithDisplayName("Value")
                .WithTooltip("Plug an input (or formula) in here. Usually 0..1; anything outside is clamped.")
                .WithDefaultValue(0f).Build();
        }
    }

    /// <summary>Reshapes a value with a response curve (the same curves considerations use).</summary>
    [Serializable]
    [Node("Math")]
    internal sealed class CurveNode : Node
    {
        public const string InputPort = "Value";
        public const string OutputPort = "Result";

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            Title = "Curve";
            Tooltip = "Reshapes a 0..1 value with a response curve.";
            DefaultColor = BotGraphColors.Math;
            CurveOptions.Define(context);
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            context.AddInputPort<float>(InputPort).WithDisplayName("Value").WithDefaultValue(0f).Build();
            context.AddOutputPort<float>(OutputPort).WithDisplayName("Result").Build();
        }
    }

    /// <summary>A small maths expression, e.g. <c>min(health, ammo) * 2</c>. Every name in it becomes a port.</summary>
    [Serializable]
    [Node("Math")]
    internal sealed class FormulaNode : Node
    {
        public const string FormulaOption = "Formula";
        public const string OutputPort = "Value";

        public string Source => this.GetOption(FormulaOption, string.Empty);

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            Title = "Formula";
            Tooltip = FormulaHelp.Summary;
            DefaultColor = BotGraphColors.Math;
            context.AddOption<string>(FormulaOption).WithDisplayName("Formula").WithTooltip(FormulaHelp.Summary)
                .WithDefaultValue("a * b").Delayed().Build();
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            var compiled = Formula.Compile(Source, new List<FormulaDiagnostic>());
            if (compiled != null) {
                foreach (string name in compiled.Inputs)
                    context.AddInputPort<float>(name).WithDefaultValue(0f).Build();
            }
            context.AddOutputPort<float>(OutputPort).WithDisplayName("Value").Build();
        }
    }

    internal static class FormulaHelp
    {
        public static string Summary
        {
            get
            {
                var text = new System.Text.StringBuilder(
                    "Type a small maths expression. Any name that isn't a function becomes an input port.\n" +
                    "Operators: + - * / % ^ < > <= >= == != and or not ( )\nFunctions:\n");
                foreach (var (name, arity, _, help) in Formula.Functions)
                    text.Append("  ").Append(name).Append('(').Append(arity == 1 ? "x" : arity == 2 ? "a, b" : "…").Append(") — ").Append(help).Append('\n');
                text.Append("Constants: pi, e, true, false");
                return text.ToString();
            }
        }
    }

    /// <summary>The response-curve options shared by considerations and curve nodes.</summary>
    internal static class CurveOptions
    {
        public const string Type = "Curve";
        public const string Slope = "Slope";
        public const string Exponent = "Exponent";
        public const string XShift = "XShift";
        public const string YShift = "YShift";
        public const string Invert = "Invert";
        public const string Custom = "CustomCurve";

        public static void Define(Node.IOptionDefinitionContext context)
        {
            context.AddOption<ResponseCurveType>(Type).WithDisplayName("Curve")
                .WithTooltip("How the value turns into a score. Linear: as is. Polynomial: slow start, fast finish. Logistic: S-shape. " +
                             "Logit: steep at the ends. Sine: smooth bump. Step: on/off at X Shift. Bell: peaks at X Shift. Custom: draw your own.")
                .WithDefaultValue(ResponseCurveType.Linear).Build();
            context.AddOption<float>(Slope).WithDisplayName("Slope").WithTooltip("Steepness.").WithDefaultValue(1f).Delayed().ShowInInspectorOnly().Build();
            context.AddOption<float>(Exponent).WithDisplayName("Exponent").WithTooltip("Curvature (Polynomial power, Logistic/Bell sharpness).")
                .WithDefaultValue(1f).Delayed().ShowInInspectorOnly().Build();
            context.AddOption<float>(XShift).WithDisplayName("X Shift").WithTooltip("Moves the curve left/right (the middle of S-curves, the edge of Step, the peak of Bell).")
                .WithDefaultValue(0f).Delayed().ShowInInspectorOnly().Build();
            context.AddOption<float>(YShift).WithDisplayName("Y Shift").WithTooltip("Moves the curve up/down.")
                .WithDefaultValue(0f).Delayed().ShowInInspectorOnly().Build();
            context.AddOption<bool>(Invert).WithDisplayName("Invert").WithTooltip("Flip it: high values give low scores.").WithDefaultValue(false).Build();
            context.AddOption<AnimationCurve>(Custom).WithDisplayName("Custom Curve")
                .WithTooltip("Used when Curve is Custom: draw any shape from (0,0) to (1,1).")
                .WithDefaultValue(AnimationCurve.Linear(0f, 0f, 1f, 1f)).ShowInInspectorOnly().Build();
        }

        public static ResponseCurve Read(INode node, out AnimationCurve custom)
        {
            var type = node.GetOption(Type, ResponseCurveType.Linear);
            var curve = ResponseCurve.Preset(type);
            curve.Slope = node.GetOption(Slope, curve.Slope);
            curve.Exponent = node.GetOption(Exponent, curve.Exponent);
            curve.XShift = node.GetOption(XShift, curve.XShift);
            curve.YShift = node.GetOption(YShift, curve.YShift);
            curve.Invert = node.GetOption(Invert, false);
            custom = type == ResponseCurveType.Custom ? node.GetOption<AnimationCurve>(Custom, null) : null;
            return curve;
        }

        /// <summary>Puts the preset's shape numbers into the options (when the curve type changes).</summary>
        public static void ApplyPreset(INode node, ResponseCurveType type)
        {
            var preset = ResponseCurve.Preset(type);
            node.GetNodeOptionByName(Slope)?.TrySetValue(preset.Slope);
            node.GetNodeOptionByName(Exponent)?.TrySetValue(preset.Exponent);
            node.GetNodeOptionByName(XShift)?.TrySetValue(preset.XShift);
            node.GetNodeOptionByName(YShift)?.TrySetValue(preset.YShift);
        }
    }

    internal static class BotGraphColors
    {
        public static Color Input => Superficial35Palette.Ocean;
        public static Color Math => Superficial35Palette.Charcoal;
        public static Color CurveLine => Superficial35Palette.Gold;
        public static Color CurveGrid => Superficial35Palette.Charcoal;
        public static Color CurveBackground => Superficial35Palette.Ink;
        public static Color LiveMarker => Superficial35Palette.Mint;

        public static Color ForChannel(BotChannel channel) => channel switch {
            BotChannel.Targeting => Superficial35Palette.Wine,
            BotChannel.Movement => Superficial35Palette.Teal,
            BotChannel.Weapons => Superficial35Palette.Clay,
            _ => Superficial35Palette.Purple,
        };
    }
}
