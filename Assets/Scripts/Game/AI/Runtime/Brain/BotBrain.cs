using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// A compiled bot brain: every action per channel, the considerations that score them, and the small programs
    /// that compute their values. Made by importing a <c>.botbrain</c> graph (or in code with
    /// <see cref="BotBrainBuilder"/>); read-only at runtime and shared by every bot using it.
    /// </summary>
    public sealed class BotBrain : ScriptableObject
    {
        [Serializable]
        public struct ActionEntry
        {
            public string Name;
            [Tooltip("Graph node this came from, for the debugger.")]
            public string NodeId;
            public BotChannel Channel;
            public TargetKind Targets;
            [Tooltip("Point actions only: the point-of-interest kind to score (empty = every point).")]
            public string PointKind;
            [SerializeReference] public BotAction Behaviour;
            public BotParam Weight;
            [Tooltip("Bonus (×(1 + momentum)) while this action and target are already running, so the bot doesn't dither.")]
            public BotParam Momentum;
            [Tooltip("Seconds the action keeps running once chosen, unless it scores 0.")]
            public float MinCommitTime;
            public int FirstConsideration;
            public int ConsiderationCount;
        }

        [Serializable]
        public struct ConsiderationEntry
        {
            public string Name;
            public string NodeId;
            /// <summary>Program giving the raw input value.</summary>
            public int Program;
            /// <summary>Curve turning the value into a score, or -1 to use the value as is (clamped 0..1).</summary>
            public int Curve;
        }

        [Serializable]
        public struct ParameterEntry
        {
            public string Name;
            public float DefaultValue;
            public string Tooltip;
        }

        [SerializeField] internal ActionEntry[] actions = Array.Empty<ActionEntry>();
        [SerializeField] internal ConsiderationEntry[] considerations = Array.Empty<ConsiderationEntry>();
        [SerializeField] internal Instr[] instructions = Array.Empty<Instr>();
        [SerializeField] internal ProgramRange[] programs = Array.Empty<ProgramRange>();
        [SerializeReference] internal BotInput[] inputs = Array.Empty<BotInput>();
        [SerializeField] internal ResponseCurve[] curves = Array.Empty<ResponseCurve>();
        [SerializeField] internal float[] curveSamples = Array.Empty<float>();
        [SerializeField] internal ParameterEntry[] parameters = Array.Empty<ParameterEntry>();

        public IReadOnlyList<ActionEntry> Actions => actions;
        public IReadOnlyList<ConsiderationEntry> Considerations => considerations;
        public IReadOnlyList<ParameterEntry> Parameters => parameters;
        public IReadOnlyList<ResponseCurve> Curves => curves;
        internal float[] CurveSamples => curveSamples;

        public int FindParameter(string parameterName)
        {
            for (int i = 0; i < parameters.Length; i++) {
                if (string.Equals(parameters[i].Name, parameterName, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        internal float RunProgram<TEnv>(int program, ref TEnv env) where TEnv : IUtilityEnvironment =>
            program >= 0 && program < programs.Length ? UtilityVM.Run(instructions, programs[program], ref env) : 0f;

        internal float EvaluateCurve(int curve, float x) =>
            curve >= 0 && curve < curves.Length ? curves[curve].Evaluate(x, curveSamples) : ResponseCurve.Saturate(x);

        internal BotInput GetInput(int index) => inputs[index];
        internal int InputCount => inputs.Length;

        /// <summary>Copies everything from <paramref name="source"/> (used by the importer to refill an existing asset).</summary>
        internal void CopyFrom(BotBrain source)
        {
            actions = source.actions;
            considerations = source.considerations;
            instructions = source.instructions;
            programs = source.programs;
            inputs = source.inputs;
            curves = source.curves;
            curveSamples = source.curveSamples;
            parameters = source.parameters;
        }
    }
}
