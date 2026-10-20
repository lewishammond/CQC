using System;

namespace CQC.Game.AI.Utility
{
    /// <summary>How one input became a score: raw provider value, then normalised, then curved (the value combined).</summary>
    public struct InputTrace
    {
        public float Raw;
        public float Normalised;
        public float Score;
        public float Weight;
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

        /// <summary>Index of the first failed precondition, or -1 when all passed.</summary>
        public int FailedPrecondition { get; set; }

        /// <summary>Inputs written this evaluation (0 when a precondition failed).</summary>
        public int InputCount { get; set; }

        /// <summary>Combiner output before the utility weight.</summary>
        public float Combined { get; set; }

        /// <summary>The utility's final score.</summary>
        public float Score { get; set; }

        public int InputCapacity => m_Inputs.Length;

        public ref InputTrace Input(int index) => ref m_Inputs[index];

        public ReadOnlySpan<InputTrace> Inputs => new ReadOnlySpan<InputTrace>(m_Inputs, 0, InputCount);

        public void Reset()
        {
            FailedPrecondition = -1;
            InputCount = 0;
            Combined = 0f;
            Score = 0f;
        }
    }
}
