using System;
using UnityEngine;

namespace CQC.Game.AI.Utility.Difficulty
{
    /// <summary>
    /// A tuning value that can differ per <see cref="UtilityDifficulty"/>, for fields on assets and components (the
    /// graph's By Difficulty node does the same for node ports). List only the difficulties that differ; every other
    /// difficulty, and null, uses <see cref="Default"/>.
    /// </summary>
    [Serializable]
    public struct ByDifficulty<T>
    {
        [Serializable]
        public struct Override
        {
            public UtilityDifficulty Difficulty;
            public T Value;
        }

        [SerializeField] private T m_Default;
        [SerializeField] private Override[] m_Overrides;

        public ByDifficulty(T defaultValue)
        {
            this = default;
            m_Default = defaultValue;
        }

        public T Default => m_Default;

        /// <summary>The value for <paramref name="difficulty"/>, or <see cref="Default"/> when it isn't overridden.</summary>
        public T Get(UtilityDifficulty difficulty)
        {
            // Plain for loop, no LINQ: sensors call this on every check.
            if (difficulty != null && m_Overrides != null)
            {
                for (int i = 0; i < m_Overrides.Length; i++)
                {
                    if (m_Overrides[i].Difficulty == difficulty)
                        return m_Overrides[i].Value;
                }
            }

            return m_Default;
        }
    }
}
