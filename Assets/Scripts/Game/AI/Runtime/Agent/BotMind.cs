using System;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.AI
{
    /// <summary>
    /// The reasoner: for each channel, scores every action against every candidate target and runs the winner.
    /// Everything is sized when the brain is assigned, so thinking allocates nothing.
    /// </summary>
    public sealed class BotMind
    {
        public const int MaxPointCandidates = 32;
        private const int ChannelCount = 4;

        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_ThinkMarker = new("BotMind.Think");
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_TickMarker = new("BotMind.TickActions");

        public sealed class ChannelState
        {
            public BotChannel Channel;
            public int FirstAction;
            public int ActionCount;
            /// <summary>Running action (brain index), or -1.</summary>
            public int Current = -1;
            public BotTarget Target;
            public float StartTime;
            public float Score;
            public readonly ChannelTrace Trace = new();
            internal float[] Scores = Array.Empty<float>();
            internal int[] OptionActions = Array.Empty<int>();
            internal BotTarget[] OptionTargets = Array.Empty<BotTarget>();
            internal int[] TraceIndex = Array.Empty<int>();
        }

        private readonly BotContext bot;
        private readonly ChannelState[] channels = new ChannelState[ChannelCount];
        private readonly int[] selectionScratch = new int[8];
        private BotAction[] behaviours = Array.Empty<BotAction>();

        public BotMind(BotContext bot)
        {
            this.bot = bot;
            for (int i = 0; i < ChannelCount; i++)
                channels[i] = new ChannelState { Channel = (BotChannel)i };
        }

        public BotBrain Brain { get; private set; }
        public DecisionHistory History { get; } = new();
        /// <summary>Record option and consideration breakdowns for the debugger.</summary>
        public bool TraceEnabled { get; set; } = UnityEngine.Application.isEditor || UnityEngine.Debug.isDebugBuild;

        public ChannelState GetChannel(BotChannel channel) => channels[(int)channel];

        /// <summary>The per-bot copy of brain action <paramref name="index"/>.</summary>
        public BotAction GetBehaviour(int index) => behaviours[index];

        internal void SetBrain(BotBrain brain)
        {
            StopAll();
            Brain = brain;
            History.Clear();
            int actionCount = brain != null ? brain.actions.Length : 0;
            behaviours = new BotAction[actionCount];
            for (int i = 0; i < actionCount; i++)
                behaviours[i] = brain.actions[i].Behaviour?.CloneForAgent();

            foreach (var channel in channels) {
                channel.FirstAction = 0;
                channel.ActionCount = 0;
                int maxOptions = 0, maxConsiderations = 0;
                for (int i = 0; i < actionCount; i++) {
                    ref var action = ref brain.actions[i];
                    if (action.Channel != channel.Channel)
                        continue;
                    if (channel.ActionCount == 0)
                        channel.FirstAction = i;
                    channel.ActionCount++;
                    int candidates = CandidateCapacity(action.Targets);
                    maxOptions += candidates;
                    maxConsiderations += candidates * action.ConsiderationCount;
                }
                channel.Scores = new float[maxOptions];
                channel.OptionActions = new int[maxOptions];
                channel.OptionTargets = new BotTarget[maxOptions];
                channel.TraceIndex = new int[maxOptions];
                channel.Trace.Allocate(maxOptions, maxConsiderations);
            }
        }

        /// <summary>Re-scores every channel and switches actions where something better came up.</summary>
        public void Think()
        {
            if (Brain == null)
                return;
            using (s_ThinkMarker.Auto()) {
                foreach (var channel in channels)
                    Decide(channel);
            }
        }

        /// <summary>Runs each channel's chosen action for this step.</summary>
        public void TickActions()
        {
            if (Brain == null)
                return;
            using (s_TickMarker.Auto()) {
                foreach (var channel in channels) {
                    if (channel.Current < 0)
                        continue;
                    bot.Channel = channel.Channel;
                    bot.TimeInAction = bot.Time - channel.StartTime;
                    bot.Target = Refresh(channel.Target);
                    behaviours[channel.Current]?.Tick(bot);
                }
            }
        }

        /// <summary>Ends every running action (e.g. when the bot is locked or dies).</summary>
        public void StopAll()
        {
            foreach (var channel in channels) {
                if (channel.Current >= 0 && channel.Current < behaviours.Length) {
                    bot.Channel = channel.Channel;
                    bot.Target = channel.Target;
                    behaviours[channel.Current]?.Exit(bot);
                }
                channel.Current = -1;
                channel.Target = default;
            }
        }

        private void Decide(ChannelState channel)
        {
            bot.Channel = channel.Channel;
            var trace = TraceEnabled ? channel.Trace : null;
            trace?.Begin(bot.Time);

            int count = 0;
            for (int a = channel.FirstAction; a < channel.FirstAction + channel.ActionCount; a++) {
                ref var action = ref Brain.actions[a];
                switch (action.Targets) {
                    case TargetKind.None:
                        Score(channel, a, BotTarget.None, ref count, trace);
                        break;
                    case TargetKind.CurrentTarget: {
                        int memory = bot.Memory.IndexOf(bot.Blackboard.TargetAgentId);
                        if (memory >= 0 && bot.Memory[memory].IsKnown(bot.Time))
                            Score(channel, a, bot.ShipTarget(memory), ref count, trace);
                        break;
                    }
                    case TargetKind.Ship:
                        for (int m = 0; m < bot.Memory.Count; m++) {
                            ref var record = ref bot.Memory[m];
                            if (record.Relation == AgentRelation.Hostile && record.IsKnown(bot.Time))
                                Score(channel, a, bot.ShipTarget(m), ref count, trace);
                        }
                        break;
                    case TargetKind.Point: {
                        var points = bot.World.Points;
                        int added = 0;
                        for (int p = 0; p < points.Count && added < MaxPointCandidates; p++) {
                            if (points[p] == null || !points[p].Matches(action.PointKind))
                                continue;
                            Score(channel, a, BotContext.PointTarget(points[p]), ref count, trace);
                            added++;
                        }
                        break;
                    }
                }
            }

            int chosen = Choose(channel, count);
            if (trace != null)
                trace.Chosen = chosen >= 0 ? channel.TraceIndex[chosen] : -1;
            if (chosen < 0) {
                Switch(channel, -1, BotTarget.None, 0f);
                return;
            }
            Switch(channel, channel.OptionActions[chosen], channel.OptionTargets[chosen], channel.Scores[chosen]);
        }

        private int Choose(ChannelState channel, int count)
        {
            // Stay committed to the running action while its minimum time lasts, as long as it still scores.
            if (channel.Current >= 0 && bot.Time - channel.StartTime < Brain.actions[channel.Current].MinCommitTime) {
                for (int i = 0; i < count; i++) {
                    if (channel.OptionActions[i] == channel.Current && channel.Scores[i] > 0f &&
                        channel.OptionTargets[i].SameAs(channel.Target))
                        return i;
                }
            }
            var skill = bot.Skill;
            return OptionSelector.Select(new ReadOnlySpan<float>(channel.Scores, 0, count), Math.Max(1, skill.TopChoices),
                skill.TopChoiceThreshold, ref bot.Random, selectionScratch);
        }

        private void Score(ChannelState channel, int actionIndex, in BotTarget target, ref int count, ChannelTrace trace)
        {
            if (count >= channel.Scores.Length)
                return;

            ref var action = ref Brain.actions[actionIndex];
            bool isCurrent = channel.Current == actionIndex && channel.Target.SameAs(target);
            bot.Target = target;
            bot.IsCurrentOption = isCurrent;
            bot.TimeInAction = isCurrent ? bot.Time - channel.StartTime : 0f;

            float weight = bot.Get(action.Weight);
            int traceOption = trace?.AddOption(new ChannelTrace.Option {
                Action = actionIndex,
                Target = target,
                Weight = weight,
            }) ?? -1;

            float score = weight > 0f ? weight : 0f;
            int n = action.ConsiderationCount;
            for (int i = 0; i < n; i++) {
                int c = action.FirstConsideration + i;
                if (score <= 0f) {
                    trace?.AddConsideration(traceOption, new ChannelTrace.ConsiderationValue { Consideration = c, Skipped = true });
                    continue;
                }
                ref var consideration = ref Brain.considerations[c];
                var env = new BrainEnvironment(bot);
                float input = Brain.RunProgram(consideration.Program, ref env);
                float value = Brain.EvaluateCurve(consideration.Curve, input);
                trace?.AddConsideration(traceOption, new ChannelTrace.ConsiderationValue {
                    Consideration = c,
                    Input = input,
                    Score = value,
                });
                score *= UtilityScoring.Compensate(value, n);
            }

            if (score > 0f && isCurrent)
                score *= 1f + Math.Max(0f, bot.Get(action.Momentum));
            if (score > 0f && bot.Skill.ScoreNoise > 0f)
                score *= 1f + bot.Skill.ScoreNoise * (bot.Random.NextFloat() * 2f - 1f);

            trace?.SetScore(traceOption, score, isCurrent);
            channel.Scores[count] = score;
            channel.OptionActions[count] = actionIndex;
            channel.OptionTargets[count] = target;
            channel.TraceIndex[count] = traceOption;
            count++;
        }

        private void Switch(ChannelState channel, int actionIndex, in BotTarget target, float score)
        {
            channel.Score = score;
            if (actionIndex == channel.Current) {
                if (!target.SameAs(channel.Target))
                    History.Add(new DecisionEvent { Time = bot.Time, Channel = channel.Channel, Action = actionIndex, Target = target, Score = score });
                channel.Target = target;
                return;
            }

            if (channel.Current >= 0) {
                bot.Target = channel.Target;
                behaviours[channel.Current]?.Exit(bot);
            }
            channel.Current = actionIndex;
            channel.Target = target;
            channel.StartTime = bot.Time;
            History.Add(new DecisionEvent { Time = bot.Time, Channel = channel.Channel, Action = actionIndex, Target = target, Score = score });
            if (actionIndex >= 0) {
                bot.Target = target;
                bot.TimeInAction = 0f;
                behaviours[actionIndex]?.Enter(bot);
            }
        }

        /// <summary>Updates a target's believed position from memory (ships move; points may too).</summary>
        private BotTarget Refresh(in BotTarget target)
        {
            if (target.IsShip) {
                int memory = bot.Memory.IndexOf(target.AgentId);
                return memory >= 0 ? bot.ShipTarget(memory) : BotTarget.None;
            }
            if (target.Kind == TargetKind.Point)
                return target.Point != null ? BotContext.PointTarget(target.Point) : BotTarget.None;
            return target;
        }

        private static int CandidateCapacity(TargetKind kind) => kind switch {
            TargetKind.Ship => BotMemory.Capacity,
            TargetKind.Point => MaxPointCandidates,
            _ => 1,
        };
    }
}
