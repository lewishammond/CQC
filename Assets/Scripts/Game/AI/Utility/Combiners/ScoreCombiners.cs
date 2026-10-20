using System;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// Default (IAUS): multiplies score^weight, then compensates so utilities with many inputs are not unfairly
    /// dragged down. Any zero input vetoes the utility.
    /// </summary>
    [Serializable, UtilityStrategy("Multiply (compensated)")]
    public sealed class MultiplyCompensatedCombiner : IScoreCombiner
    {
        public float Combine(ReadOnlySpan<WeightedScore> scores)
        {
            float product = 1f;
            int counted = 0;
            foreach (WeightedScore entry in scores)
            {
                if (entry.Weight <= 0f)
                    continue;
                product *= Mathf.Pow(Mathf.Clamp01(entry.Score), entry.Weight);
                counted++;
                if (product <= 0f)
                    return 0f;
            }

            if (counted <= 1)
                return product;

            float modification = 1f - 1f / counted;
            float makeUp = (1f - product) * modification;
            return Mathf.Clamp01(product + makeUp * product);
        }
    }

    /// <summary>Sum(score * weight) / Sum(weight). Simple, but a bad input can be masked by good ones.</summary>
    [Serializable, UtilityStrategy("Weighted Average")]
    public sealed class WeightedAverageCombiner : IScoreCombiner
    {
        public float Combine(ReadOnlySpan<WeightedScore> scores)
        {
            float sum = 0f;
            float totalWeight = 0f;
            foreach (WeightedScore entry in scores)
            {
                if (entry.Weight <= 0f)
                    continue;
                sum += entry.Score * entry.Weight;
                totalWeight += entry.Weight;
            }
            return totalWeight > 0f ? sum / totalWeight : 1f;
        }
    }

    /// <summary>The weakest input decides. Zero-weight inputs are skipped; other weights are ignored.</summary>
    [Serializable, UtilityStrategy("Min")]
    public sealed class MinCombiner : IScoreCombiner
    {
        public float Combine(ReadOnlySpan<WeightedScore> scores)
        {
            float min = 1f;
            foreach (WeightedScore entry in scores)
            {
                if (entry.Weight > 0f && entry.Score < min)
                    min = entry.Score;
            }
            return min;
        }
    }
}
