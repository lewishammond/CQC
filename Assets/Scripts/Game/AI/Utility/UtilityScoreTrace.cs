using System;

namespace CQC.Game.AI.Utility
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

        public UtilityScoreTrace(int inputCapacity)
        {
            m_Inputs = new InputTrace[Math.Max(0, inputCapacity)];
            Reset();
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

        public int InputCapacity => m_Inputs.Length;

        public ref InputTrace Input(int index) => ref m_Inputs[index];

        public ReadOnlySpan<InputTrace> Inputs => new ReadOnlySpan<InputTrace>(m_Inputs, 0, InputCount);

        public void Reset()
        {
            FailedPrecondition = -1;
            InputCount = 0;
            Score = 0f;
        }
    }
}
