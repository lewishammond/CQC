using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>The agent hosting a set of brains that evaluate side by side.</summary>
    public interface IUtilityAgent
    {
        GameObject Owner { get; }

        /// <summary>Owner component lookup, cached after the first call. Returns null when absent.</summary>
        T GetCachedComponent<T>() where T : class;

        /// <summary>The brain with <paramref name="id"/>, or null.</summary>
        IUtilityBrain GetBrain(UtilityBrainId id);
    }
}
