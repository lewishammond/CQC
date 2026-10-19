using System;

namespace CQC.Game.AI
{
    /// <summary>
    /// How consideration scores combine into an option's score (the Infinite Axis Utility System rules): scores are
    /// multiplied, so any 0 vetoes the option, and each is first nudged up a little so options with many
    /// considerations aren't punished just for having more of them.
    /// </summary>
    public static class UtilityScoring
    {
        /// <summary>Compensates one consideration <paramref name="score"/> for an option with <paramref name="count"/> of them.</summary>
        public static float Compensate(float score, int count)
        {
            if (count <= 1)
                return score;
            float modification = 1f - 1f / count;
            float makeUp = (1f - score) * modification;
            return score + makeUp * score;
        }

        /// <summary>Combines <paramref name="scores"/> into one 0..1 value.</summary>
        public static float Combine(ReadOnlySpan<float> scores)
        {
            float result = 1f;
            for (int i = 0; i < scores.Length; i++) {
                result *= Compensate(scores[i], scores.Length);
                if (result <= 0f)
                    return 0f;
            }
            return result;
        }
    }

    /// <summary>A tiny deterministic random number generator (xorshift32); a struct, so it never allocates.</summary>
    [Serializable]
    public struct BotRandom
    {
        private uint state;

        public BotRandom(uint seed)
        {
            state = seed == 0 ? 0x9E3779B9u : seed;
        }

        /// <summary>A value in [0, 1).</summary>
        public float NextFloat()
        {
            if (state == 0)
                state = 0x9E3779B9u;
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8) * (1f / 16777216f);
        }

        /// <summary>A value in [<paramref name="min"/>, <paramref name="max"/>).</summary>
        public float Range(float min, float max) => min + (max - min) * NextFloat();
    }

    /// <summary>
    /// Picks the option to act on: the best one, or — for less predictable bots — a score-weighted random pick among
    /// the top few within <c>threshold</c> of the best.
    /// </summary>
    public static class OptionSelector
    {
        /// <param name="scores">Score per option; options with a score of 0 or less are never picked.</param>
        /// <param name="topCount">How many of the best options may be picked from (1 = always the best).</param>
        /// <param name="threshold">Options below <c>best × threshold</c> are not considered (0..1).</param>
        /// <param name="scratch">Working space of at least <paramref name="topCount"/> entries.</param>
        /// <returns>The chosen index, or -1 when nothing scores above 0.</returns>
        public static int Select(ReadOnlySpan<float> scores, int topCount, float threshold, ref BotRandom random,
            Span<int> scratch)
        {
            int best = -1;
            for (int i = 0; i < scores.Length; i++) {
                if (scores[i] > 0f && (best < 0 || scores[i] > scores[best]))
                    best = i;
            }
            if (best < 0 || topCount <= 1)
                return best;

            // Keep the top N indices by score (insertion into a short sorted list).
            topCount = Math.Min(topCount, scratch.Length);
            float cutoff = scores[best] * Math.Clamp(threshold, 0f, 1f);
            int kept = 0;
            for (int i = 0; i < scores.Length; i++) {
                float score = scores[i];
                if (score <= 0f || score < cutoff)
                    continue;
                int slot = kept < topCount ? kept++ : topCount;
                while (slot > 0 && scores[scratch[slot - 1]] < score) {
                    if (slot < topCount)
                        scratch[slot] = scratch[slot - 1];
                    slot--;
                }
                if (slot < topCount)
                    scratch[slot] = i;
            }

            float total = 0f;
            for (int i = 0; i < kept; i++)
                total += scores[scratch[i]];
            float pick = random.NextFloat() * total;
            for (int i = 0; i < kept; i++) {
                pick -= scores[scratch[i]];
                if (pick < 0f)
                    return scratch[i];
            }
            return scratch[0];
        }
    }
}
