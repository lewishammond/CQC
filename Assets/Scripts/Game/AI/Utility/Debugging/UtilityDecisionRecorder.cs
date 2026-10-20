using System;
using System.Collections.Generic;

namespace CQC.Game.AI.Utility.Debugging
{
    /// <summary>
    /// Records every evaluation of an agent's brains into fixed-size ring buffers (preallocated; no per-tick
    /// allocations). Only costs anything while attached. Compiled only with CQC_DEBUG_AI_DECISIONS.
    /// </summary>
    public sealed class UtilityDecisionRecorder : IUtilityBrainObserver
    {
        public const int DefaultCapacity = 600;

        private readonly BrainHistory[] m_Histories;

        public UtilityDecisionRecorder(UtilityBrainSet set, int capacity = DefaultCapacity)
        {
            Set = set ?? throw new ArgumentNullException(nameof(set));
            Capacity = Math.Max(1, capacity);
            m_Histories = new BrainHistory[set.Brains.Count];
            for (int i = 0; i < m_Histories.Length; i++)
                m_Histories[i] = new BrainHistory(set, set.Brains[i], Capacity);
        }

        public UtilityBrainSet Set { get; }
        public int Capacity { get; }
        public bool IsAttached { get; private set; }
        public IReadOnlyList<BrainHistory> Histories => m_Histories;

        public void Attach()
        {
            if (IsAttached)
                return;
            Set.AddObserver(this);
            IsAttached = true;
        }

        public void Detach()
        {
            if (!IsAttached)
                return;
            Set.RemoveObserver(this);
            IsAttached = false;
        }

        public void Clear()
        {
            foreach (BrainHistory history in m_Histories)
                history.Clear();
        }

        public void OnBrainEvaluated(UtilityBrain brain)
        {
            if (brain.Set == Set && brain.Index < m_Histories.Length)
                m_Histories[brain.Index].Record(brain);
        }
    }

    /// <summary>
    /// One brain's recorded evaluations. Index 0 is the oldest kept entry. Per entry: time, frame, winner, and per
    /// option the utility/math/final scores, failed precondition and every input's raw/normalised/score values.
    /// </summary>
    public sealed class BrainHistory
    {
        private readonly UtilityBrainSet m_Set;
        private readonly int m_OptionCount;
        private readonly int[] m_InputOffsets;
        private readonly int m_InputsPerEntry;

        private readonly float[] m_Times;
        private readonly int[] m_Frames;
        private readonly int[] m_Winners;
        private readonly int[] m_RunnerUps;
        private readonly bool[] m_Changed;
        private readonly float[] m_UtilityScores;
        private readonly float[] m_ProgramScores;
        private readonly float[] m_FinalScores;
        private readonly bool[] m_Momentum;
        private readonly int[] m_FailedPreconditions;
        private readonly int[] m_InputCounts;
        private readonly InputTrace[] m_Inputs;

        private int m_Head;

        internal BrainHistory(UtilityBrainSet set, UtilityBrain brain, int capacity)
        {
            m_Set = set;
            Brain = brain;
            Capacity = capacity;
            m_OptionCount = brain.OptionCount;

            m_InputOffsets = new int[m_OptionCount];
            int inputs = 0;
            for (int i = 0; i < m_OptionCount; i++)
            {
                m_InputOffsets[i] = inputs;
                IUtility utility = set.GetUtility(brain.Definition.Options[i].Utility);
                inputs += utility?.InputCount ?? 0;
            }
            m_InputsPerEntry = inputs;

            m_Times = new float[capacity];
            m_Frames = new int[capacity];
            m_Winners = new int[capacity];
            m_RunnerUps = new int[capacity];
            m_Changed = new bool[capacity];
            m_UtilityScores = new float[capacity * m_OptionCount];
            m_ProgramScores = new float[capacity * m_OptionCount];
            m_FinalScores = new float[capacity * m_OptionCount];
            m_Momentum = new bool[capacity * m_OptionCount];
            m_FailedPreconditions = new int[capacity * m_OptionCount];
            m_InputCounts = new int[capacity * m_OptionCount];
            m_Inputs = new InputTrace[capacity * m_InputsPerEntry];
        }

        public UtilityBrain Brain { get; }
        public int Capacity { get; }
        public int Count { get; private set; }
        public int OptionCount => m_OptionCount;

        public void Clear()
        {
            Count = 0;
            m_Head = 0;
        }

        internal void Record(UtilityBrain brain)
        {
            int slot = m_Head;
            m_Head = (m_Head + 1) % Capacity;
            if (Count < Capacity)
                Count++;

            BrainDecision decision = brain.Current;
            m_Times[slot] = decision.Time;
            m_Frames[slot] = decision.Frame;
            m_Winners[slot] = decision.Option;
            m_RunnerUps[slot] = decision.RunnerUpOption;
            m_Changed[slot] = decision.Changed;

            for (int o = 0; o < m_OptionCount; o++)
            {
                ref OptionTrace option = ref brain.Trace.Option(o);
                int cell = slot * m_OptionCount + o;
                m_UtilityScores[cell] = option.UtilityScore;
                m_ProgramScores[cell] = option.ProgramScore;
                m_FinalScores[cell] = option.FinalScore;
                m_Momentum[cell] = option.MomentumApplied;

                UtilityScoreTrace utility = m_Set.GetUtilityTrace(option.Utility);
                m_FailedPreconditions[cell] = utility.FailedPrecondition;
                int capacity = (o + 1 < m_OptionCount ? m_InputOffsets[o + 1] : m_InputsPerEntry) - m_InputOffsets[o];
                int count = Math.Min(utility.InputCount, capacity);
                m_InputCounts[cell] = count;
                int baseIndex = slot * m_InputsPerEntry + m_InputOffsets[o];
                for (int i = 0; i < count; i++)
                    m_Inputs[baseIndex + i] = utility.Input(i);
            }
        }

        /// <summary>Ring slot of entry <paramref name="index"/> (0 = oldest).</summary>
        private int Slot(int index)
        {
            if ((uint)index >= (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return (m_Head - Count + index + Capacity) % Capacity;
        }

        public float Time(int index) => m_Times[Slot(index)];
        public int Frame(int index) => m_Frames[Slot(index)];
        public int Winner(int index) => m_Winners[Slot(index)];
        public int RunnerUp(int index) => m_RunnerUps[Slot(index)];
        public bool Changed(int index) => m_Changed[Slot(index)];
        public float UtilityScore(int index, int option) => m_UtilityScores[Slot(index) * m_OptionCount + option];
        public float ProgramScore(int index, int option) => m_ProgramScores[Slot(index) * m_OptionCount + option];
        public float FinalScore(int index, int option) => m_FinalScores[Slot(index) * m_OptionCount + option];
        public bool MomentumApplied(int index, int option) => m_Momentum[Slot(index) * m_OptionCount + option];
        public int FailedPrecondition(int index, int option) => m_FailedPreconditions[Slot(index) * m_OptionCount + option];

        public ReadOnlySpan<InputTrace> Inputs(int index, int option)
        {
            int slot = Slot(index);
            int count = m_InputCounts[slot * m_OptionCount + option];
            return new ReadOnlySpan<InputTrace>(m_Inputs, slot * m_InputsPerEntry + m_InputOffsets[option], count);
        }
    }
}
