using Game.Utils;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Pool;

namespace Game.Weapons
{
    public class GameObjectPool : MonoBehaviour
    {
        // Runtime state is exposed to the ExtDebug pool menu.
        private GameObject m_LoadedPrefab;
        private Transform m_PoolInactiveTransform;
        private ObjectPool<GameObject> m_Pool;
        private int m_MaxCapacity;
        private int m_MaxUseCount;
        private bool m_HasWarnedAboutCapacity;
        private bool m_IsPrewarming;

        public IObjectPool<GameObject> Pool => m_Pool;
        public string DisplayName => m_LoadedPrefab != null ? m_LoadedPrefab.name : name;
        public int CurrentUseCount => m_Pool?.CountActive ?? 0;
        public int MaxUseCount => m_MaxUseCount;
        public int MaxCapacity => m_MaxCapacity;
        public float CurrentUseRate => m_MaxCapacity == 0 ? 0f : (float)CurrentUseCount / m_MaxCapacity;
        public float MaxUseRate => m_MaxCapacity == 0 ? 0f : (float)m_MaxUseCount / m_MaxCapacity;

        internal void Initialize(GameObject loadedPrefab, int initialSize, int maxCapacity)
        {
            m_LoadedPrefab = loadedPrefab;
            m_MaxCapacity = Mathf.Max(initialSize, maxCapacity);
            m_PoolInactiveTransform = new GameObject("Inactive Objects").transform;
            m_PoolInactiveTransform.SetParent(transform);
            m_Pool = new ObjectPool<GameObject>(OnCreate, OnTake, OnReturned, OnDestroyed,
                collectionCheck: true, defaultCapacity: initialSize, maxSize: m_MaxCapacity);
            m_IsPrewarming = true;
            m_Pool.PreWarm(initialSize);
            m_IsPrewarming = false;
        }

        private void OnReturned(GameObject obj)
        {
            obj.SetActive(false);
            obj.transform.SetParent(m_PoolInactiveTransform);
        }

        private void OnTake(GameObject obj)
        {
            obj.SetActive(true);
            obj.transform.SetParent(null);
            if (!m_IsPrewarming)
                RecordUsage();
        }

        private GameObject OnCreate()
        {
            var go = Instantiate(m_LoadedPrefab, m_PoolInactiveTransform, true);
            go.SetActive(false);

            if (!go.TryGetComponent(out IReturnToPool<GameObject> returner))
            {
                returner = go.AddComponent<ReturnToPool>();
            }

            returner.SetPool(m_Pool);
            return go;
        }

        private void OnDestroyed(GameObject obj)
        {
            Destroy(obj);
        }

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
