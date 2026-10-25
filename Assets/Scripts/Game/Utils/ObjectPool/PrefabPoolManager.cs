using System;
using System.Collections.Generic;
using CQC.Game.Loading;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Utils.ObjectPools
{
    [Serializable]
    public class PoolDefinition
    {
        [SerializeField] private AssetReferenceGameObject prefab;
        [SerializeField, Min(1)] private int initialSize = 20;
        [SerializeField, Min(1)] private int maxSize = 200;

        public AssetReferenceGameObject Prefab => prefab;
        public int InitialSize => initialSize;
        public int MaxSize => maxSize;
    }

    [DefaultExecutionOrder(-1000)]
    public partial class PrefabPoolManager : MonoBehaviour, IMustLoadBeforePlay
    {
        private static PrefabPoolManager s_instance;
        public static PrefabPoolManager Instance
        {
            get
            {
                if (s_instance)
                    return s_instance;

                s_instance = FindAnyObjectByType<PrefabPoolManager>(FindObjectsInactive.Include);
                if (s_instance == null)
                    throw new InvalidOperationException($"A {nameof(PrefabPoolManager)} must be present in the scene.");

                return s_instance;
            }
        }

        [SerializeField] private List<PoolDefinition> pools = new();
        private readonly Dictionary<string, GameObjectPool> m_Pools = new();
        private readonly HashSet<AssetReferenceGameObject> m_RequestedReferences = new();
        private bool m_IsLoaded;
        private bool m_IsLoading;
        private bool m_HasLoadFailed;
        private float m_LoadProgress;
        private string m_LoadingStatus = "Waiting for object pools";
        public bool IsLoaded => m_IsLoaded;
        public bool HasLoadFailed => m_HasLoadFailed;
        public float LoadProgress => m_LoadProgress;
        public string LoadingStatus => m_LoadingStatus;

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }
            s_instance = this;

#if CQC_DEBUG_OBJECTPOOLS && EXT_DEBUG_ENABLE
            RegisterDebugger();
#endif
        }

        public async Awaitable LoadBeforePlayAsync()
        {
            if (m_IsLoaded || m_HasLoadFailed)
                return;

            if (m_IsLoading)
            {
                while (this != null && !m_IsLoaded && !m_HasLoadFailed)
                    await Awaitable.NextFrameAsync();
                return;
            }

            m_IsLoading = true;
            m_LoadProgress = 0f;

            for (var i = 0; i < pools.Count; i++)
            {
                var definition = pools[i];
                if (definition.Prefab == null || !definition.Prefab.RuntimeKeyIsValid())
                {
                    FailLoad($"Pool {i + 1} has no valid Addressable prefab reference.");
                    return;
                }

                var key = definition.Prefab.AssetGUID;
                if (m_Pools.ContainsKey(key))
                {
                    m_LoadProgress = (float)(i + 1) / pools.Count;
                    continue;
                }

                m_LoadingStatus = $"Loading pool {i + 1} of {pools.Count}";
                m_RequestedReferences.Add(definition.Prefab);
                var loadOperation = definition.Prefab.LoadAssetAsync<GameObject>();
                while (!loadOperation.IsDone)
                    await Awaitable.NextFrameAsync();

                // OnDestroy released the handle: the scene was unloaded mid-load, so there is nothing left to fill.
                if (this == null || !loadOperation.IsValid())
                {
                    m_IsLoading = false;
                    return;
                }

                if (loadOperation.Status != UnityEngine.ResourceManagement.AsyncOperations.AsyncOperationStatus.Succeeded ||
                    loadOperation.Result == null)
                {
                    var exception = loadOperation.OperationException;
                    definition.Prefab.ReleaseAsset();
                    m_RequestedReferences.Remove(definition.Prefab);
                    FailLoad($"Failed to load Addressable prefab for pool {i + 1} " +
                             $"(GUID '{definition.Prefab.AssetGUID}', status {loadOperation.Status}): {exception}");
                    return;
                }

                CreatePool(definition.Prefab, loadOperation.Result, definition.InitialSize, definition.MaxSize);
                m_LoadProgress = (float)(i + 1) / pools.Count;
            }

            m_LoadingStatus = "Object pools ready";
            m_IsLoaded = true;
            m_IsLoading = false;
        }

        public GameObjectPool GetPool(AssetReferenceGameObject prefabReference)
        {
            if (!m_IsLoaded)
                throw new InvalidOperationException("Object pools were requested before game readiness completed.");

            if (prefabReference == null || !m_Pools.TryGetValue(prefabReference.AssetGUID, out var pool))
                throw new KeyNotFoundException("No preloaded pool exists for this Addressable prefab reference.");

            return pool;
        }

        public GameObjectPool CreatePool(AssetReferenceGameObject prefabReference, GameObject loadedPrefab, int initialSize, int maxSize)
        {
            if (prefabReference == null || !prefabReference.RuntimeKeyIsValid())
                throw new ArgumentException("A valid Addressable prefab reference is required.", nameof(prefabReference));

            if (loadedPrefab == null)
                throw new ArgumentNullException(nameof(loadedPrefab));

            var key = prefabReference.AssetGUID;
            if (m_Pools.ContainsKey(key))
                throw new InvalidOperationException($"A pool for '{loadedPrefab.name}' already exists.");

            var poolObject = new GameObject($"Pool {loadedPrefab.name}", typeof(GameObjectPool));
            poolObject.transform.SetParent(transform);
            var pool = poolObject.GetComponent<GameObjectPool>();
            pool.Initialize(loadedPrefab, initialSize, maxSize);
            m_Pools.Add(key, pool);
            return pool;
        }

        private void FailLoad(string error)
        {
            m_LoadingStatus = error;
            m_HasLoadFailed = true;
            m_IsLoading = false;
            Debug.LogError(error, this);
        }

        private void OnDestroy()
        {
            foreach (var prefab in m_RequestedReferences)
            {
                if (prefab.OperationHandle.IsValid())
                    prefab.ReleaseAsset();
            }

            m_RequestedReferences.Clear();

            if (s_instance == this)
                s_instance = null;
        }
    }
}
