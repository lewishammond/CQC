using System;
using System.Text;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Scoring;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Utility.Runtime
{
    /// <summary>A brain's published choice. Plain value; the full breakdown is in <see cref="UtilityBrain.Trace"/>.</summary>
    public readonly struct BrainDecision
    {
        public static BrainDecision None => new BrainDecision(-1, -1, null, null, null, 0f, -1, 0f, 0f, -1, false);

        /// <summary>Winning option index into <see cref="BrainDefinition.Options"/>, or -1 for no winner.</summary>
        public readonly int Option;
        /// <summary>Winning utility index into <see cref="UtilityGraphAsset.Utilities"/>, or -1.</summary>
        public readonly int Utility;
        /// <summary>The winner's action, or null for no winner (or a utility with no action set). Compare by reference.</summary>
        public readonly UtilityActionId Action;
        /// <summary>For a winner with a For Each node: the target it chose (e.g. the enemy to attack). Otherwise null.</summary>
        public readonly Object Target;
        /// <summary>The winning utility's name, for logs and debugging; don't branch on it.</summary>
        public readonly string OptionName;
        public readonly float Score;
        public readonly int RunnerUpOption;
        public readonly float RunnerUpScore;
        public readonly float Time;
        public readonly int Frame;
        /// <summary>True when the winner differs from the previous decision.</summary>
        public readonly bool Changed;

        public BrainDecision(int option, int utility, UtilityActionId action, Object target, string optionName,
            float score, int runnerUpOption, float runnerUpScore, float time, int frame, bool changed)
        {
            Option = option;
            Utility = utility;
            Action = action;
            Target = target;
            OptionName = optionName;
            Score = score;
            RunnerUpOption = runnerUpOption;
            RunnerUpScore = runnerUpScore;
            Time = time;
            Frame = frame;
            Changed = changed;
        }

        public bool HasWinner => Option >= 0;

        /// <summary>How far ahead of the runner-up the winner was.</summary>
        public float Margin => RunnerUpOption >= 0 ? Score - RunnerUpScore : Score;

        public override string ToString() => HasWinner ? $"{OptionName} ({Score:0.###})" : "(no winner)";
    }

    /// <summary>Per-option breakdown of a brain's latest evaluation.</summary>
    public struct OptionTrace
    {
        public int Utility;
        /// <summary>The utility's own score.</summary>
        public float UtilityScore;
        /// <summary>After momentum; the value compared to pick the winner.</summary>
        public float FinalScore;
        public bool MomentumApplied;
        /// <summary>Scored 0 because it stopped winning less than its Cooldown ago.</summary>
        public bool OnCooldown;
        /// <summary>Kept winning because its Commit Time hasn't passed, though another option scored higher.</summary>
        public bool Committed;
        /// <summary>Picked at random among the options close to the best (the brain's Variety).</summary>
        public bool PickedForVariety;
        /// <summary>The best target this option was scored against, or null.</summary>
        public Object Target;
    }

    /// <summary>Why a brain decided what it did. Preallocated and overwritten each evaluation.</summary>
    public sealed class BrainTrace
    {
        private readonly OptionTrace[] m_Options;

        public BrainTrace(int optionCount) => m_Options = new OptionTrace[optionCount];

        public int OptionCount => m_Options.Length;
        public ref OptionTrace Option(int index) => ref m_Options[index];
        public ReadOnlySpan<OptionTrace> Options => m_Options;

        /// <summary>Human-readable explanation. Allocates; debug use only.</summary>
        public void AppendExplanation(StringBuilder builder, UtilityBrain brain)
        {
            BrainDecision decision = brain.Current;
            builder.Append(brain.Name).Append(": ").Append(decision.ToString());
            if (decision.HasWinner && decision.RunnerUpOption >= 0)
            {
                builder.Append(" beat ").Append(brain.GetOptionName(decision.RunnerUpOption))
                    .Append(" by ").Append(decision.Margin.ToString("0.###"));
            }
            builder.AppendLine();

            for (int i = 0; i < m_Options.Length; i++)
            {
                ref OptionTrace option = ref m_Options[i];
                builder.Append(i == decision.Option ? "  > " : "    ").Append(brain.GetOptionName(i))
                    .Append(" = ").Append(option.FinalScore.ToString("0.###"));
                if (option.Target != null)
                    builder.Append(" @ ").Append(option.Target.name);
                if (option.MomentumApplied)
                    builder.Append(" +momentum");
                if (option.OnCooldown)
                    builder.Append(" (cooling down)");
                if (option.Committed)
                    builder.Append(" (committed)");
                if (option.PickedForVariety)
                    builder.Append(" (variety pick)");
                builder.AppendLine();

                UtilityScoreTrace utility = brain.Set.GetUtilityTrace(option.Utility);
                if (utility.FailedPrecondition >= 0)
                {
                    builder.Append("        requires ").Append(brain.GetRequirementName(option.Utility, utility.FailedPrecondition))
                        .AppendLine(" failed");
                    continue;
                }
                if (utility.TargetCount == 0)
                {
                    builder.AppendLine("        no targets found");
                    continue;
                }

                ReadOnlySpan<InputTrace> inputs = utility.Inputs;
                for (int j = 0; j < inputs.Length; j++)
                {
                    builder.Append("        ").Append(brain.GetInputName(option.Utility, j)).Append(": ")
                        .Append(inputs[j].Raw.ToString("0.###")).Append(" → ").AppendLine(inputs[j].Score.ToString("0.###"));
                }
            }
        }
    }
}
