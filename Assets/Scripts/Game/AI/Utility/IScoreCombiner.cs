using System;

namespace CQC.Game.AI.Utility
{
    /// <summary>One input's 0..1 score and its importance, as handed to an <see cref="IScoreCombiner"/>.</summary>
    public struct WeightedScore
    {
        public float Score;
        public float Weight;

        public WeightedScore(float score, float weight)
        {
            Score = score;
            Weight = weight;
        }
    }

    /// <summary>Combines a utility's input scores into one 0..1 score. Mark implementations <c>[Serializable]</c>.</summary>
    public interface IScoreCombiner
    {
        float Combine(ReadOnlySpan<WeightedScore> scores);
    }
}
