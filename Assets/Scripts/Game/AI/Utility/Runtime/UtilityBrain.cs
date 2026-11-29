using System;
using CQC.Game.AI.Utility.Definitions;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Utility.Runtime
{
    /// <summary>Per-agent runtime state of one decision layer. Created by <see cref="UtilityBrainSet"/>.</summary>
    public sealed class UtilityBrain : IUtilityBrain
    {
        private readonly float[] m_Scores;
        private readonly float[] m_StoppedWinningAt;
        private float m_WinnerSince;
        private float m_WinnerLastScoredAt = float.NegativeInfinity;

        /// <summary>
        /// A committed winner survives its score dropping to 0 for this long (a target flickering out of perception for a
        /// frame or two), so the brain doesn't snap to its fallback and back.
        /// </summary>
        public const float CommitDropoutGrace = 0.25f;
        private Object m_ScoringTarget;
        private bool m_ScoringTargets;
        private BrainDecision m_Pending;
        private float m_LastEvaluationTime = float.NaN;

        /// <summary>Swaps in the same brain compiled for another difficulty; scores and history carry on.</summary>
        internal void SetDefinition(BrainDefinition definition) => Definition = definition;

        internal UtilityBrain(UtilityBrainSet set, int index, BrainDefinition definition)
        {
            Set = set;
            Index = index;
            Definition = definition;
            m_Scores = new float[definition.Options.Count];
            m_StoppedWinningAt = new float[definition.Options.Count];
            Array.Fill(m_StoppedWinningAt, float.NegativeInfinity);
            Trace = new BrainTrace(definition.Options.Count);
            Current = BrainDecision.None;
        }

        public UtilityBrainSet Set { get; }
        public int Index { get; }
        public BrainDefinition Definition { get; private set; }
        public BrainTrace Trace { get; }

        public UtilityBrainId Id => Definition.Id;
        public string Name => Definition.Id != null ? Definition.Id.name : $"Brain {Index}";
        public IUtilityAgent Agent => Set.Agent;
        public BrainDecision Current { get; private set; }

        /// <summary>The current winner's action, or null. Shorthand for <c>Current.Action</c>.</summary>
        public UtilityActionId CurrentAction => Current.Action;
        public float Time { get; private set; }
        public float DeltaTime { get; private set; }

        public Object Target => m_ScoringTargets ? m_ScoringTarget : Current.Target;

        /// <summary>Effective seconds between evaluations after agent overrides; 0 = every tick.</summary>
        public float Interval { get; internal set; }

        /// <summary>Time this brain next becomes due.</summary>
        public float NextTickTime { get; internal set; }

        public int OptionCount => m_Scores.Length;

        public UtilityActionId GetOptionAction(int option) =>
            option >= 0 && option < Definition.Options.Count ? Set.GetUtility(Definition.Options[option])?.Action : null;

        public string GetOptionName(int option)
        {
            if (option < 0 || option >= Definition.Options.Count)
                return "(none)";
            Utility utility = Set.GetUtility(Definition.Options[option]);
            return utility != null ? utility.Name : "(missing)";
        }

        /// <summary>Display name of a utility's input, for debug output.</summary>
        public string GetInputName(int utilityIndex, int input)
        {
            Utility utility = Set.GetUtility(utilityIndex);
            return utility != null && input >= 0 && input < utility.Inputs.Count ? utility.Inputs[input].Label : $"input {input}";
        }

        /// <summary>Display name of a failed requirement (see <see cref="UtilityScoreTrace.FailedPrecondition"/>).</summary>
        public string GetRequirementName(int utilityIndex, int requirement)
        {
            Utility utility = Set.GetUtility(utilityIndex);
            if (utility == null)
                return $"#{requirement}";
            if (requirement == utility.Requires.Count)
                return $"{utility.GetType().Name}.CanRun";
            return requirement >= 0 && requirement < utility.Requires.Count
                ? utility.Requires[requirement]?.GetType().Name ?? "(missing)"
                : $"#{requirement}";
        }

        /// <summary>Scores every option and stores the result unpublished, so siblings still see the old snapshot.</summary>
        internal void EvaluatePending(float time, int frame)
        {
            DeltaTime = float.IsNaN(m_LastEvaluationTime) ? 0f : time - m_LastEvaluationTime;
            Time = time;

            int previous = Current.Option;
            float momentum = Definition.Momentum;
            int winner = -1;
            for (int i = 0; i < m_Scores.Length; i++)
            {
                int utility = Definition.Options[i];
                ref OptionTrace trace = ref Trace.Option(i);

                float utilityScore = Set.ScoreUtility(utility, this);
                bool applyMomentum = i == previous && momentum > 0f && utilityScore > 0f;
                bool onCooldown = i != previous && IsCoolingDown(i, time);
                float final = onCooldown ? 0f : applyMomentum ? utilityScore * (1f + momentum) : utilityScore;

                trace.Utility = utility;
                trace.Target = Set.GetLastUtilityTarget(utility);
                trace.UtilityScore = utilityScore;
                trace.FinalScore = final;
                trace.MomentumApplied = applyMomentum;
                trace.OnCooldown = onCooldown;
                trace.Committed = false;
                trace.PickedForVariety = false;
                m_Scores[i] = final;

                if (final >= Definition.MinimumScore && final > 0f && (winner < 0 || final > m_Scores[winner]))
                    winner = i;
            }

            if (previous >= 0 && m_Scores[previous] > 0f)
                m_WinnerLastScoredAt = time;

            // A committed winner whose score blinks to 0 for a tick (a flickering precondition) keeps the decision,
            // even when another option would win that tick; otherwise two exclusive options flip-flop every frame.
            if (previous >= 0 && winner != previous && m_Scores[previous] <= 0f && RidesOutDropout(previous, time))
            {
                Trace.Option(previous).Committed = true;
                Object heldTarget = Current.Target != null ? Current.Target : null;
                m_Pending = new BrainDecision(previous, Definition.Options[previous], GetOptionAction(previous), heldTarget,
                    GetOptionName(previous), 0f, -1, 0f, time, frame, false);
                return;
            }

            if (previous >= 0 && winner != previous && IsCommitted(previous, time))
            {
                winner = previous;
                Trace.Option(previous).Committed = true;
            }
            else if (winner >= 0 && Definition.Variety > 0f)
                winner = PickWithVariety(winner, previous);

            if (winner != previous)
            {
                if (previous >= 0)
                    m_StoppedWinningAt[previous] = time;
                m_WinnerSince = time;
                m_WinnerLastScoredAt = time;
            }

            int runnerUp = -1;
            for (int i = 0; i < m_Scores.Length; i++)
            {
                if (i != winner && (runnerUp < 0 || m_Scores[i] > m_Scores[runnerUp]))
                    runnerUp = i;
            }

            m_Pending = new BrainDecision(
                winner,
                winner >= 0 ? Definition.Options[winner] : -1,
                winner >= 0 ? GetOptionAction(winner) : null,
                winner >= 0 ? Set.GetLastUtilityTarget(Definition.Options[winner]) : null,
                winner >= 0 ? GetOptionName(winner) : null,
                winner >= 0 ? m_Scores[winner] : 0f,
                runnerUp,
                runnerUp >= 0 ? m_Scores[runnerUp] : 0f,
                time,
                frame,
                winner != previous);
        }

        /// <summary>
        /// Picks at random between options scoring within Variety of the best. The current winner stays while it is
        /// in that range, so variety changes the choice only when the brain would switch anyway.
        /// </summary>
        private int PickWithVariety(int best, int previous)
        {
            float floor = m_Scores[best] * (1f - Definition.Variety);
            if (previous >= 0 && CanWin(previous) && m_Scores[previous] >= floor)
                return previous;

            int count = 0;
            for (int i = 0; i < m_Scores.Length; i++)
            {
                if (CanWin(i) && m_Scores[i] >= floor)
                    count++;
            }
            if (count <= 1)
                return best;

            int pick = Set.Random.Next(count);
            for (int i = 0; i < m_Scores.Length; i++)
            {
                if (!CanWin(i) || m_Scores[i] < floor || pick-- > 0)
                    continue;
                Trace.Option(i).PickedForVariety = true;
                return i;
            }
            return best;
        }

        private bool CanWin(int option) => m_Scores[option] > 0f && m_Scores[option] >= Definition.MinimumScore;

        /// <summary>The option stopped winning less than its utility's Cooldown ago.</summary>
        private bool IsCoolingDown(int option, float time)
        {
            Utility utility = Set.GetUtility(Definition.Options[option]);
            return utility != null && utility.Cooldown > 0f && time - m_StoppedWinningAt[option] < utility.Cooldown;
        }

        /// <summary>The current winner has won for less than its Commit Time and still scores above 0.</summary>
        private bool IsCommitted(int option, float time)
        {
            Utility utility = Set.GetUtility(Definition.Options[option]);
            return utility != null && utility.CommitTime > 0f && m_Scores[option] > 0f
                   && time - m_WinnerSince < utility.CommitTime;
        }

        /// <summary>The current winner is inside its Commit Time and scored above 0 less than <see cref="CommitDropoutGrace"/> ago.</summary>
        private bool RidesOutDropout(int option, float time)
        {
            Utility utility = Set.GetUtility(Definition.Options[option]);
            return utility != null && utility.CommitTime > 0f && time - m_WinnerSince < utility.CommitTime + CommitDropoutGrace
                   && time - m_WinnerLastScoredAt < CommitDropoutGrace;
        }

        internal void BeginTarget(Object target)
        {
            m_ScoringTargets = true;
            m_ScoringTarget = target;
        }

        internal void EndTarget()
        {
            m_ScoringTargets = false;
            m_ScoringTarget = null;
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
