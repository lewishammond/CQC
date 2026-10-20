using System;
using System.Text;

namespace CQC.Game.AI.Utility
{
    /// <summary>A brain's published choice. Plain value; the full breakdown is in <see cref="UtilityBrain.Trace"/>.</summary>
    public readonly struct BrainDecision
    {
        public static BrainDecision None => new BrainDecision(-1, -1, null, 0f, -1, 0f, 0f, -1, false);

        /// <summary>Winning option index into <see cref="BrainDefinition.Options"/>, or -1 for no winner.</summary>
        public readonly int Option;
        /// <summary>Winning utility index into <see cref="UtilityGraphAsset.Utilities"/>, or -1.</summary>
        public readonly int Utility;
        public readonly string OptionName;
        public readonly float Score;
        public readonly int RunnerUpOption;
        public readonly float RunnerUpScore;
        public readonly float Time;
        public readonly int Frame;
        /// <summary>True when the winner differs from the previous decision.</summary>
        public readonly bool Changed;

        public BrainDecision(int option, int utility, string optionName, float score, int runnerUpOption,
            float runnerUpScore, float time, int frame, bool changed)
        {
            Option = option;
            Utility = utility;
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
        /// <summary>The primary utility's own score.</summary>
        public float UtilityScore;
        /// <summary>After the option's math chain (equals UtilityScore when there is none).</summary>
        public float ProgramScore;
        /// <summary>After momentum; the value the selector saw.</summary>
        public float FinalScore;
        public bool MomentumApplied;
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
                if (!option.ProgramScore.Equals(option.UtilityScore))
                    builder.Append(" (utility ").Append(option.UtilityScore.ToString("0.###")).Append(" → math ")
                        .Append(option.ProgramScore.ToString("0.###")).Append(')');
                if (option.MomentumApplied)
                    builder.Append(" +momentum");
                builder.AppendLine();

                UtilityScoreTrace utility = brain.Set.GetUtilityTrace(option.Utility);
                if (utility.FailedPrecondition >= 0)
                {
                    builder.Append("        precondition ").Append(utility.FailedPrecondition).AppendLine(" failed");
                    continue;
                }

                ReadOnlySpan<InputTrace> inputs = utility.Inputs;
                for (int j = 0; j < inputs.Length; j++)
                {
                    builder.Append("        input ").Append(j).Append(": raw ").Append(inputs[j].Raw.ToString("0.###"))
                        .Append(" → norm ").Append(inputs[j].Normalised.ToString("0.###"))
                        .Append(" → score ").Append(inputs[j].Score.ToString("0.###"))
                        .Append(" (w ").Append(inputs[j].Weight.ToString("0.##")).AppendLine(")");
                }
            }
        }
    }
}
