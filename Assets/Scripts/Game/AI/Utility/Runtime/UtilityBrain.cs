using System;

namespace CQC.Game.AI.Utility
{
    /// <summary>Per-agent runtime state of one decision layer. Created by <see cref="UtilityBrainSet"/>.</summary>
    public sealed class UtilityBrain : IUtilityBrain
    {
        private readonly float[] m_Scores;
        private BrainDecision m_Pending;
        private float m_LastEvaluationTime = float.NaN;

        internal UtilityBrain(UtilityBrainSet set, int index, BrainDefinition definition)
        {
            Set = set;
            Index = index;
            Definition = definition;
            m_Scores = new float[definition.Options.Count];
            Trace = new BrainTrace(definition.Options.Count);
            Current = BrainDecision.None;
        }

        public UtilityBrainSet Set { get; }
        public int Index { get; }
        public BrainDefinition Definition { get; }
        public BrainTrace Trace { get; }

        public UtilityBrainId Id => Definition.Id;
        public string Name => Definition.Id != null ? Definition.Id.name : $"Brain {Index}";
        public IUtilityAgent Agent => Set.Agent;
        public BrainDecision Current { get; private set; }
        public float Time { get; private set; }
        public float DeltaTime { get; private set; }

        /// <summary>Effective seconds between evaluations after agent overrides; 0 = every tick.</summary>
        public float Interval { get; internal set; }

        /// <summary>Time this brain next becomes due.</summary>
        public float NextTickTime { get; internal set; }

        public int OptionCount => m_Scores.Length;

        public string GetOptionName(int option)
        {
            if (option < 0 || option >= Definition.Options.Count)
                return "(none)";
            IUtility utility = Set.GetUtility(Definition.Options[option].Utility);
            return utility != null ? utility.Name : "(missing)";
        }

        /// <summary>Scores every option and stores the result unpublished, so siblings still see the old snapshot.</summary>
        internal void EvaluatePending(float time, int frame)
        {
            DeltaTime = float.IsNaN(m_LastEvaluationTime) ? 0f : time - m_LastEvaluationTime;
            Time = time;

            int previous = Current.Option;
            float momentum = Definition.Momentum;
            for (int i = 0; i < m_Scores.Length; i++)
            {
                BrainOption option = Definition.Options[i];
                ref OptionTrace trace = ref Trace.Option(i);

                float utilityScore = Set.ScoreUtility(option.Utility, this);
                float programScore = option.Program == null || option.Program.IsEmpty
                    ? utilityScore
                    : option.Program.Evaluate(Set.ScoreSourceFor(this));

                bool applyMomentum = i == previous && momentum > 0f && programScore > 0f;
                float final = applyMomentum ? programScore * (1f + momentum) : programScore;

                trace.Utility = option.Utility;
                trace.UtilityScore = utilityScore;
                trace.ProgramScore = programScore;
                trace.FinalScore = final;
                trace.MomentumApplied = applyMomentum;
                m_Scores[i] = final;
            }

            IUtilitySelector selector = Definition.Selector ?? UtilityBrainSet.DefaultSelector;
            int winner = selector.Select(m_Scores, Definition.MinimumScore, Set.Random);
            if (winner >= m_Scores.Length)
                winner = -1;

            int runnerUp = -1;
            for (int i = 0; i < m_Scores.Length; i++)
            {
                if (i != winner && (runnerUp < 0 || m_Scores[i] > m_Scores[runnerUp]))
                    runnerUp = i;
            }

            m_Pending = new BrainDecision(
                winner,
                winner >= 0 ? Definition.Options[winner].Utility : -1,
                winner >= 0 ? GetOptionName(winner) : null,
                winner >= 0 ? m_Scores[winner] : 0f,
                runnerUp,
                runnerUp >= 0 ? m_Scores[runnerUp] : 0f,
                time,
                frame,
                winner != previous);
        }

        internal bool Publish(float time)
        {
            Current = m_Pending;
            m_LastEvaluationTime = time;
            return m_Pending.Changed;
        }

        public ReadOnlySpan<float> Scores => m_Scores;
    }
}
