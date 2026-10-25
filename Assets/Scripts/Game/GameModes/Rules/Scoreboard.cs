using System;
using System.Collections.Generic;
using Game.Player;

namespace CQC.Game.GameModes.Modes.Rules
{
    /// <summary>Non-generic handle so <see cref="MatchRuleContext"/> can hold scoreboards of any type.</summary>
    public interface IScoreboard
    {
        /// <summary>
        /// Raised with the new total whenever any score changes, as a float so UI can observe any scoreboard type.
        /// </summary>
        event Action<IScoreable, float> ValueChanged;

        /// <summary>The current score of <paramref name="key"/> as a float; 0 if it has none yet.</summary>
        float GetValue(IScoreable key);

        void Clear();

        /// <summary>Copies every recorded score into <paramref name="results"/> as a float, e.g. for the results screen.</summary>
        void ReadScores(IDictionary<IScoreable, float> results);
    }

    /// <summary>
    /// Per-match scores, kept against each <see cref="IScoreable"/> (player or team). Only <see cref="IntScoreboard"/> and <see cref="FloatScoreboard"/> can exist:
    /// the constructor is private protected, so no other assembly can add a value type.
    /// </summary>
    public abstract class Scoreboard<TValue> : IScoreboard
        where TValue : struct, IComparable<TValue>
    {
        private readonly Dictionary<IScoreable, TValue> m_Scores = new();

        public event Action<IScoreable, TValue> ScoreChanged;
        public event Action<IScoreable, float> ValueChanged;

        private protected Scoreboard() { }

        public IReadOnlyDictionary<IScoreable, TValue> Scores => m_Scores;

        public TValue Get(IScoreable key) => m_Scores.GetValueOrDefault(key);

        public void Add(IScoreable key, TValue amount)
        {
            TValue score = AddValues(Get(key), amount);
            m_Scores[key] = score;
            ScoreChanged?.Invoke(key, score);
            ValueChanged?.Invoke(key, ToFloat(score));
        }

        public float GetValue(IScoreable key) => ToFloat(Get(key));

        public void Clear() => m_Scores.Clear();

        public void ReadScores(IDictionary<IScoreable, float> results)
        {
            foreach (var pair in m_Scores)
                results[pair.Key] = ToFloat(pair.Value);
        }

        protected abstract TValue AddValues(TValue a, TValue b);
        private protected abstract float ToFloat(TValue value);
    }

    public sealed class IntScoreboard : Scoreboard<int>
    {
        protected override int AddValues(int a, int b) => a + b;
        private protected override float ToFloat(int value) => value;
    }

    public sealed class FloatScoreboard : Scoreboard<float>
    {
        protected override float AddValues(float a, float b) => a + b;
        private protected override float ToFloat(float value) => value;
    }
}
