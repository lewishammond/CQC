using System;
using UnityEngine;
using Random = System.Random;

namespace CQC.Game.AI.Utility
{
    /// <summary>Default: the highest score at or above the minimum wins; ties go to the earlier option.</summary>
    [Serializable, UtilityStrategy("Highest Score")]
    public sealed class HighestScoreSelector : IUtilitySelector
    {
        public int Select(ReadOnlySpan<float> scores, float minimumScore, Random random)
        {
            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < scores.Length; i++)
            {
                if (scores[i] >= minimumScore && scores[i] > bestScore)
                {
                    best = i;
                    bestScore = scores[i];
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Weighted random among the top N qualifying options, ignoring any below <c>relativeCutoff</c> x best.
    /// Adds variety without picking clearly bad options.
    /// </summary>
    [Serializable, UtilityStrategy("Weighted Random (Top N)")]
    public sealed class WeightedRandomTopNSelector : IUtilitySelector
    {
        private const int MaxCandidates = 16;

        [SerializeField, Range(1, MaxCandidates)] private int topN = 3;
        [Tooltip("Options scoring below this fraction of the best are never picked.")]
        [SerializeField, Range(0f, 1f)] private float relativeCutoff = 0.75f;

        public WeightedRandomTopNSelector() { }

        public WeightedRandomTopNSelector(int topN, float relativeCutoff)
        {
            this.topN = topN;
            this.relativeCutoff = relativeCutoff;
        }

        public int Select(ReadOnlySpan<float> scores, float minimumScore, Random random)
        {
            int count = Mathf.Clamp(topN, 1, MaxCandidates);
            Span<int> picks = stackalloc int[count];
            int picked = 0;

            // Insertion into a small descending top-N list.
            for (int i = 0; i < scores.Length; i++)
            {
                if (scores[i] < minimumScore)
                    continue;
                int slot = picked;
                while (slot > 0 && scores[picks[slot - 1]] < scores[i])
                    slot--;
                if (slot >= count)
                    continue;
                for (int j = Mathf.Min(picked, count - 1); j > slot; j--)
                    picks[j] = picks[j - 1];
                picks[slot] = i;
                if (picked < count)
                    picked++;
            }

            if (picked == 0)
                return -1;

            float cutoff = scores[picks[0]] * relativeCutoff;
            float total = 0f;
            int eligible = 0;
            for (; eligible < picked && scores[picks[eligible]] >= cutoff; eligible++)
                total += scores[picks[eligible]];

            if (total <= 0f || random == null)
                return picks[0];

            double roll = random.NextDouble() * total;
            for (int i = 0; i < eligible; i++)
            {
                roll -= scores[picks[i]];
                if (roll <= 0d)
                    return picks[i];
            }
            return picks[eligible - 1];
        }
    }
}
