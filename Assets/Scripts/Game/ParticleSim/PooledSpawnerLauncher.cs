using System;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.ParticleSim
{
    [DisallowMultipleComponent]
    public sealed class PooledSpawnerLauncher : MonoBehaviour
    {
        [SerializeField] private AssetReferenceGameObject spawnerPrefab;
        [SerializeField] private bool spawnOnStart = true;

        public AssetReferenceGameObject SpawnerPrefab { get => spawnerPrefab; set => spawnerPrefab = value; }
        public bool SpawnOnStart { get => spawnOnStart; set => spawnOnStart = value; }
        public Spawner ActiveSpawner { get; private set; }

        private async void Start()
        {
            if (spawnOnStart)
                await SpawnAsync();
        }

        public async Awaitable<Spawner> SpawnAsync()
        {
            if (spawnerPrefab == null || !spawnerPrefab.RuntimeKeyIsValid())
                throw new InvalidOperationException("A valid Addressable spawner prefab is required.");

            var manager = PrefabPoolManager.Instance;
            if (!manager.IsLoaded)
                await manager.LoadBeforePlayAsync();

            if (manager.HasLoadFailed)
                throw new InvalidOperationException(manager.LoadingStatus);

            var instance = manager.GetPool(spawnerPrefab).Pool.Get();
            if (!instance.TryGetComponent(out Spawner spawner))
            {
                manager.GetPool(spawnerPrefab).Pool.Release(instance);
                throw new InvalidOperationException("The pooled spawner prefab does not contain a Spawner component.");
            }

            instance.transform.SetPositionAndRotation(transform.position, transform.rotation);
            ActiveSpawner = spawner;
            spawner.Spawn();
            return spawner;
        }
    }
}
