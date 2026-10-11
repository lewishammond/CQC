using System;
using System.Collections.Generic;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>Non-generic handle so <see cref="MatchRuleContext"/> can hold scoreboards of any type.</summary>
    public interface IScoreboard
    {
        void Clear();
    }

    /// <summary>
    /// Per-match scores. Only <see cref="IntScoreboard{TKey}"/> and <see cref="FloatScoreboard{TKey}"/> can exist:
    /// the constructor is private protected, so no other assembly can add a value type.
    /// </summary>
    public abstract class Scoreboard<TKey, TValue> : IScoreboard
        where TValue : struct, IComparable<TValue>
    {
        private readonly Dictionary<TKey, TValue> m_Scores = new();

        public event Action<TKey, TValue> ScoreChanged;

        private protected Scoreboard() { }

        public IReadOnlyDictionary<TKey, TValue> Scores => m_Scores;

        public TValue Get(TKey key) => m_Scores.GetValueOrDefault(key);

        public void Add(TKey key, TValue amount)
        {
            TValue score = AddValues(Get(key), amount);
            m_Scores[key] = score;
            ScoreChanged?.Invoke(key, score);
        }

        public void Clear() => m_Scores.Clear();

        protected abstract TValue AddValues(TValue a, TValue b);
    }

    public sealed class IntScoreboard<TKey> : Scoreboard<TKey, int>
    {
        protected override int AddValues(int a, int b) => a + b;
    }

    public sealed class FloatScoreboard<TKey> : Scoreboard<TKey, float>
    {
        protected override float AddValues(float a, float b) => a + b;
    }
}
