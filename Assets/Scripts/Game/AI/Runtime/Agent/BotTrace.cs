using System;

namespace CQC.Game.AI
{
    /// <summary>
    /// The latest decision of one channel, kept for the AI Debugger: every option scored, and the raw value and score of
    /// each of its considerations. Buffers are sized once; recording allocates nothing.
    /// </summary>
    public sealed class ChannelTrace
    {
        public struct Option
        {
            public int Action;
            public BotTarget Target;
            public float Weight;
            /// <summary>Final score, after weight, momentum and noise.</summary>
            public float Score;
            public bool Momentum;
            public int FirstConsideration;
            public int ConsiderationCount;
        }

        public struct ConsiderationValue
        {
            public int Consideration;
            public float Input;
            public float Score;
            /// <summary>Not evaluated because an earlier consideration already scored 0.</summary>
            public bool Skipped;
        }

        private Option[] options = Array.Empty<Option>();
        private ConsiderationValue[] considerations = Array.Empty<ConsiderationValue>();

        public int OptionCount { get; private set; }
        public int ConsiderationCount { get; private set; }
        /// <summary>Index into the options of the one chosen, or -1.</summary>
        public int Chosen { get; internal set; } = -1;
        public float Time { get; internal set; }

        public ref readonly Option GetOption(int index) => ref options[index];
        public ref readonly ConsiderationValue GetConsideration(int index) => ref considerations[index];

        internal void Allocate(int optionCapacity, int considerationCapacity)
        {
            options = new Option[optionCapacity];
            considerations = new ConsiderationValue[considerationCapacity];
        }

        internal void Begin(float time)
        {
            Time = time;
            OptionCount = 0;
            ConsiderationCount = 0;
            Chosen = -1;
        }

        internal int AddOption(in Option option)
        {
            if (OptionCount >= options.Length)
                return -1;
            options[OptionCount] = option;
            options[OptionCount].FirstConsideration = ConsiderationCount;
            options[OptionCount].ConsiderationCount = 0;
            return OptionCount++;
        }

        internal void AddConsideration(int option, in ConsiderationValue value)
        {
            if (option < 0 || ConsiderationCount >= considerations.Length)
                return;
            considerations[ConsiderationCount++] = value;
            options[option].ConsiderationCount++;
        }

        internal void SetScore(int option, float score, bool momentum)
        {
            if (option < 0)
                return;
            options[option].Score = score;
            options[option].Momentum = momentum;
        }
    }

    /// <summary>One entry in a bot's decision history: which action (and target) a channel switched to.</summary>
    public struct DecisionEvent
    {
        public float Time;
        public BotChannel Channel;
        /// <summary>Brain action index, or -1 for "nothing".</summary>
        public int Action;
        public BotTarget Target;
        public float Score;
    }

    /// <summary>A bot's recent decisions (the last <see cref="Capacity"/> switches), for the debugger's timeline.</summary>
    public sealed class DecisionHistory
    {
        public const int Capacity = 256;

        private readonly DecisionEvent[] events = new DecisionEvent[Capacity];
        private int start;

        public int Count { get; private set; }

        /// <summary>Oldest first.</summary>
        public ref readonly DecisionEvent this[int index] => ref events[(start + index) % Capacity];

        internal void Add(in DecisionEvent decision)
        {
            if (Count < Capacity) {
                events[(start + Count) % Capacity] = decision;
                Count++;
            } else {
                events[start] = decision;
                start = (start + 1) % Capacity;
            }
        }

        internal void Clear()
        {
            start = 0;
            Count = 0;
        }
    }
}
