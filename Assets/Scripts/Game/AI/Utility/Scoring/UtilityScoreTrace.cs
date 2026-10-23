using System;
using CQC.Game.AI.Utility.Nodes;

namespace CQC.Game.AI.Utility.Scoring
{
    /// <summary>How one input became a score: the provider's raw value, then the curve's output.</summary>
    public struct InputTrace
    {
        public float Raw;
        public float Score;
    }

    /// <summary>
    /// Why a utility scored what it did on its latest evaluation. Preallocated per agent and overwritten every
    /// evaluation, so copy values out if you need to keep them.
    /// </summary>
    public sealed class UtilityScoreTrace
    {
        private readonly InputTrace[] m_Inputs;
        private readonly InputTrace[] m_Nested;

        /// <param name="nestedCapacity">Inputs inside operations, depth first (see <see cref="UtilityInput.NestedCount"/>).</param>
        public UtilityScoreTrace(int inputCapacity, int nestedCapacity = 0)
        {
            m_Inputs = new InputTrace[Math.Max(0, inputCapacity)];
            m_Nested = new InputTrace[Math.Max(0, nestedCapacity)];
            Reset();
        }

        /// <summary>A trace sized for <paramref name="utility"/>'s inputs and the inputs inside its operations.</summary>
        public static UtilityScoreTrace For(Utility utility)
        {
            if (utility == null)
                return new UtilityScoreTrace(0);
            int nested = 0;
            foreach (UtilityInput input in utility.Inputs)
                nested += input.NestedCount;
            return new UtilityScoreTrace(utility.Inputs.Count, nested);
        }

        /// <summary>
        /// Index of the failed precondition in <see cref="Utility.Requires"/>; <c>Requires.Count</c> means the
        /// utility's own <c>CanRun</c> failed; -1 when all passed.
        /// </summary>
        public int FailedPrecondition { get; set; }

        /// <summary>Inputs written this evaluation (0 when a precondition failed).</summary>
        public int InputCount { get; set; }

        /// <summary>The utility's final score.</summary>
        public float Score { get; set; }

        /// <summary>Targets found for a utility with a For Each node; -1 for a utility without one.</summary>
        public int TargetCount { get; set; }

        public int InputCapacity => m_Inputs.Length;

        public ref InputTrace Input(int index) => ref m_Inputs[index];

        public ReadOnlySpan<InputTrace> Inputs => new ReadOnlySpan<InputTrace>(m_Inputs, 0, InputCount);

        public int NestedCapacity => m_Nested.Length;

        /// <summary>An input inside an operation, in depth-first order of the utility's inputs.</summary>
        public ref InputTrace Nested(int index) => ref m_Nested[index];

        public void Reset()
        {
            FailedPrecondition = -1;
            InputCount = 0;
            Score = 0f;
            TargetCount = -1;
        }

        /// <summary>Copies another trace of the same utility.</summary>
        public void CopyFrom(UtilityScoreTrace other)
        {
            FailedPrecondition = other.FailedPrecondition;
            InputCount = other.InputCount;
            Score = other.Score;
            TargetCount = other.TargetCount;
            Array.Copy(other.m_Inputs, m_Inputs, Math.Min(m_Inputs.Length, other.m_Inputs.Length));
            Array.Copy(other.m_Nested, m_Nested, Math.Min(m_Nested.Length, other.m_Nested.Length));
        }
    }
}
