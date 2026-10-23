using UnityEngine;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Definitions;

namespace CQC.Game.AI.Utility.Runtime
{
    /// <summary>The agent hosting a set of brains that evaluate side by side.</summary>
    public interface IUtilityAgent
    {
        GameObject Owner { get; }

        /// <summary>The difficulty this agent plays at; picks the graph's By Difficulty values. Null = Default.</summary>
        UtilityDifficulty Difficulty { get; }

        /// <summary>Owner component lookup, cached after the first call. Returns null when absent.</summary>
        T GetCachedComponent<T>() where T : class;

        /// <summary>The brain with <paramref name="id"/>, or null.</summary>
        IUtilityBrain GetBrain(UtilityBrainId id);
    }
}
