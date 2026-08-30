using CQC.Game.Utils;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Pool;

namespace CQC.Game.Utils.ObjectPools
{
    public partial class GameObjectPool : MonoBehaviour
    {
        private GameObject m_LoadedPrefab;
        private Transform m_PoolInactiveTransform;
        private ObjectPool<GameObject> m_Pool;

        public IObjectPool<GameObject> Pool => m_Pool;

        internal void Initialize(GameObject loadedPrefab, int initialSize, int maxCapacity)
        {
            m_LoadedPrefab = loadedPrefab;
            var capacity = Mathf.Max(initialSize, maxCapacity);
#if CQC_DEBUG_OBJECTPOOLS
            m_MaxCapacity = capacity;
#endif
            m_PoolInactiveTransform = new GameObject("Inactive Objects").transform;
            m_PoolInactiveTransform.SetParent(transform);
            m_Pool = new ObjectPool<GameObject>(OnCreate, OnTake, OnReturned, OnDestroyed,
                collectionCheck: true, defaultCapacity: initialSize, maxSize: capacity);
#if CQC_DEBUG_OBJECTPOOLS
            m_IsPrewarming = true;
#endif
            m_Pool.PreWarm(initialSize);
#if CQC_DEBUG_OBJECTPOOLS
            m_IsPrewarming = false;
#endif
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
#if CQC_DEBUG_OBJECTPOOLS
            if (!m_IsPrewarming)
                RecordUsage();
#endif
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
            if(Application.isPlaying)
                Destroy(obj);
        }
    }
}
