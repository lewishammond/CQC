using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>A value expression while building a brain: a constant, input, parameter, curve or formula.</summary>
    public sealed class BrainValue
    {
        internal BrainValue(Instr[] code)
        {
            Code = code;
        }

        internal Instr[] Code { get; }

        internal bool IsConstant(out float value)
        {
            value = Code.Length == 1 && Code[0].Op == OpCode.Const ? Code[0].Value : 0f;
            return Code.Length == 1 && Code[0].Op == OpCode.Const;
        }

        public static BrainValue Constant(float value) => new(new[] { Instr.Constant(value) });

        public static implicit operator BrainValue(float value) => Constant(value);
    }

    /// <summary>Thrown when a brain can't be built; <see cref="Exception.Message"/> says why in designer terms.</summary>
    public sealed class BotBrainBuildException : Exception
    {
        public BotBrainBuildException(string message) : base(message) { }
    }

    /// <summary>
    /// Builds a <see cref="BotBrain"/> in code. The graph importer uses it, and so can tests and quick experiments:
    /// <code>
    /// var b = new BotBrainBuilder();
    /// var range = b.Parameter("PreferredRange", 12f);
    /// b.Action("Chase", BotChannel.Movement, TargetKind.CurrentTarget, new ChaseAction { preferredRange = b.Bind(range) })
    ///  .Consider("Far away", b.Input(new DistanceToTargetInput()), ResponseCurve.Linear);
    /// var brain = b.Build();
    /// </code>
    /// </summary>
    public sealed class BotBrainBuilder
    {
        private readonly List<ActionBuilder> actions = new();
        private readonly List<Instr> instructions = new();
        private readonly List<ProgramRange> programs = new();
        private readonly List<BotInput> inputs = new();
        private readonly List<ResponseCurve> curves = new();
        private readonly List<float> curveSamples = new();
        private readonly List<BotBrain.ParameterEntry> parameters = new();

        /// <summary>A tunable graph variable. Difficulty profiles can override it by name.</summary>
        public BrainValue Parameter(string name, float defaultValue, string tooltip = null)
        {
            int index = parameters.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            if (index < 0) {
                index = parameters.Count;
                parameters.Add(new BotBrain.ParameterEntry { Name = name, DefaultValue = defaultValue, Tooltip = tooltip });
            }
            return new BrainValue(new[] { new Instr(OpCode.Param, index) });
        }

        /// <summary>The value of <paramref name="input"/> at evaluation time.</summary>
        public BrainValue Input(BotInput input)
        {
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            int index = inputs.IndexOf(input);
            if (index < 0) {
                index = inputs.Count;
                inputs.Add(input);
            }
            return new BrainValue(new[] { new Instr(OpCode.Input, index) });
        }

        /// <summary><paramref name="value"/> passed through <paramref name="curve"/>.</summary>
        public BrainValue Curve(BrainValue value, ResponseCurve curve, AnimationCurve custom = null)
        {
            int index = AddCurve(curve, custom);
            return new BrainValue(Concat(value.Code, new Instr(OpCode.Curve, index)));
        }

        /// <summary>
        /// A designer formula; every name it uses must be given in <paramref name="inputs"/>.
        /// Throws <see cref="BotBrainBuildException"/> with the formula's errors.
        /// </summary>
        public BrainValue Formula(string formula, params (string name, BrainValue value)[] inputs)
        {
            var diagnostics = new List<FormulaDiagnostic>();
            var compiled = CQC.Game.AI.Formula.Compile(formula, diagnostics);
            if (compiled == null)
                throw new BotBrainBuildException($"Formula '{formula}': {diagnostics[0]}");

            var slots = new BrainValue[compiled.Inputs.Length];
            for (int i = 0; i < slots.Length; i++) {
                foreach (var (name, value) in inputs) {
                    if (name == compiled.Inputs[i])
                        slots[i] = value;
                }
                slots[i] ??= BrainValue.Constant(0f);
            }
            return FromFormula(compiled, slots);
        }

        /// <summary>Splices <paramref name="slots"/> into a compiled formula.</summary>
        public BrainValue FromFormula(CompiledFormula formula, IReadOnlyList<BrainValue> slots)
        {
            var code = new List<Instr>();
            foreach (var instr in formula.Program) {
                if (instr.Op == OpCode.Slot) {
                    var slot = instr.Arg < slots.Count ? slots[instr.Arg] : null;
                    code.AddRange(slot != null ? slot.Code : new[] { Instr.Constant(0f) });
                } else {
                    code.Add(instr);
                }
            }
            return new BrainValue(code.ToArray());
        }

        /// <summary>A <see cref="BotParam"/> that reads <paramref name="value"/> (constant values stay plain numbers).</summary>
        public BotParam Bind(BrainValue value)
        {
            if (value.IsConstant(out float constant))
                return new BotParam(constant);
            return BotParam.Wired(0f, AddProgram(value));
        }

        public ActionBuilder Action(string name, BotChannel channel, TargetKind targets, BotAction behaviour)
        {
            var action = new ActionBuilder(this, name, channel, targets, behaviour);
            actions.Add(action);
            return action;
        }

        public BotBrain Build()
        {
            var brain = ScriptableObject.CreateInstance<BotBrain>();
            var actionEntries = new List<BotBrain.ActionEntry>();
            var considerationEntries = new List<BotBrain.ConsiderationEntry>();
            // Channels are evaluated in order; keeping their actions together lets the reasoner index ranges.
            foreach (BotChannel channel in Enum.GetValues(typeof(BotChannel))) {
                foreach (var action in actions) {
                    if (action.Channel != channel)
                        continue;
                    var entry = action.Entry;
                    entry.FirstConsideration = considerationEntries.Count;
                    entry.ConsiderationCount = action.Considerations.Count;
                    considerationEntries.AddRange(action.Considerations);
                    actionEntries.Add(entry);
                }
            }

            brain.actions = actionEntries.ToArray();
            brain.considerations = considerationEntries.ToArray();
            brain.instructions = instructions.ToArray();
            brain.programs = programs.ToArray();
            brain.inputs = inputs.ToArray();
            brain.curves = curves.ToArray();
            brain.curveSamples = curveSamples.ToArray();
            brain.parameters = parameters.ToArray();
            return brain;
        }

        internal int AddProgram(BrainValue value)
        {
            int depth = UtilityVM.MeasureStack(value.Code);
            if (depth < 0)
                throw new BotBrainBuildException("A value is missing one of its inputs.");
            if (depth > UtilityVM.MaxStack)
                throw new BotBrainBuildException("A value is too deeply nested (too many formulas inside formulas).");
            programs.Add(new ProgramRange(instructions.Count, value.Code.Length));
            instructions.AddRange(value.Code);
            return programs.Count - 1;
        }

        internal int AddCurve(ResponseCurve curve, AnimationCurve custom)
        {
            if (curve.Type == ResponseCurveType.Custom) {
                curve.SampleOffset = curveSamples.Count;
                var samples = new float[ResponseCurve.CustomSampleCount];
                ResponseCurve.Bake(custom, samples, 0);
                curveSamples.AddRange(samples);
            }
            curves.Add(curve);
            return curves.Count - 1;
        }

        private static Instr[] Concat(Instr[] code, Instr last)
        {
            var result = new Instr[code.Length + 1];
            Array.Copy(code, result, code.Length);
            result[^1] = last;
            return result;
        }

        /// <summary>Fills in one action; returned by <see cref="BotBrainBuilder.Action"/>.</summary>
        public sealed class ActionBuilder
        {
            private readonly BotBrainBuilder owner;
            internal BotBrain.ActionEntry Entry;
            internal readonly List<BotBrain.ConsiderationEntry> Considerations = new();

            internal ActionBuilder(BotBrainBuilder owner, string name, BotChannel channel, TargetKind targets,
                BotAction behaviour)
            {
                this.owner = owner;
                Entry = new BotBrain.ActionEntry {
                    Name = name,
                    Channel = channel,
                    Targets = targets,
                    Behaviour = behaviour ?? throw new ArgumentNullException(nameof(behaviour)),
                    Weight = 1f,
                    Momentum = 0.25f,
                };
            }

            internal BotChannel Channel => Entry.Channel;

            public ActionBuilder Weight(BrainValue weight)
            {
                Entry.Weight = owner.Bind(weight);
                return this;
            }

            public ActionBuilder Momentum(BrainValue momentum)
            {
                Entry.Momentum = owner.Bind(momentum);
                return this;
            }

            public ActionBuilder MinCommitTime(float seconds)
            {
                Entry.MinCommitTime = Mathf.Max(0f, seconds);
                return this;
            }

            public ActionBuilder PointKind(string kind)
            {
                Entry.PointKind = kind;
                return this;
            }

            public ActionBuilder NodeId(string nodeId)
            {
                Entry.NodeId = nodeId;
                return this;
            }

            /// <summary>Adds a consideration: <paramref name="value"/> through <paramref name="curve"/> (none = use as is).</summary>
            public ActionBuilder Consider(string name, BrainValue value, ResponseCurve? curve = null,
                AnimationCurve custom = null, string nodeId = null)
            {
                Considerations.Add(new BotBrain.ConsiderationEntry {
                    Name = name,
                    NodeId = nodeId,
                    Program = owner.AddProgram(value),
                    Curve = curve.HasValue ? owner.AddCurve(curve.Value, custom) : -1,
                });
                return this;
            }
        }
    }
}
