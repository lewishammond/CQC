#if CQC_DEBUG_OBJECTPOOLS
using UnityEngine;

namespace CQC.Game.Utils.ObjectPools
{
    public partial class GameObjectPool
    {
        private int m_MaxCapacity;
        private int m_MaxUseCount;
        private bool m_HasWarnedAboutCapacity;
        private bool m_IsPrewarming;

        public string DisplayName => m_LoadedPrefab != null ? m_LoadedPrefab.name : name;
        public int CurrentUseCount => m_Pool?.CountActive ?? 0;
        public int MaxUseCount => m_MaxUseCount;
        public int MaxCapacity => m_MaxCapacity;
        public float CurrentUseRate => m_MaxCapacity == 0 ? 0f : (float)CurrentUseCount / m_MaxCapacity;
        public float MaxUseRate => m_MaxCapacity == 0 ? 0f : (float)m_MaxUseCount / m_MaxCapacity;

        private void RecordUsage()
        {
            var currentUse = CurrentUseCount;
            m_MaxUseCount = Mathf.Max(m_MaxUseCount, currentUse);

            if (currentUse > m_MaxCapacity && !m_HasWarnedAboutCapacity)
            {
                Debug.LogWarning($"Object pool '{DisplayName}' exceeded its configured capacity " +
                                 $"({m_MaxCapacity}). Current concurrent use: {currentUse}.", this);
                m_HasWarnedAboutCapacity = true;
            }
            else if (currentUse <= m_MaxCapacity)
            {
                m_HasWarnedAboutCapacity = false;
            }
        }
    }
}
#endif
