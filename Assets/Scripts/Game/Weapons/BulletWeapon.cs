using CQC.Game.Utils.ObjectPools;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Weapons
{
    public class BulletWeapon : Weapon
    {
        [SerializeField] private Transform launchTransform;
        [SerializeField] private BulletWeaponProfile profile;
        [SerializeField] private AssetReferenceGameObject bulletPrefab;

        private GameObjectPool m_GamePool;
        private ITimer bulletTimer;
        private bool m_IsFiring;
        private bool m_IsPoolReady;
        private Collider2D[] ownerColliders;
        private readonly List<Collider2D> ownerColliderBuffer = new();

        private void Awake()
        {
            var ownerBody = GetComponentInParent<Rigidbody2D>();
            var ownerRoot = ownerBody != null ? ownerBody.transform : transform.root;
            ownerColliderBuffer.Clear();
            ownerRoot.GetComponentsInChildren(true, ownerColliderBuffer);
            ownerColliders = ownerColliderBuffer.ToArray();
        }

        private void Start()
        {
            StartCoroutine(WaitForPool());
        }

        private System.Collections.IEnumerator WaitForPool()
        {
            yield return new WaitUntil(() => PrefabPoolManager.Instance.IsLoaded || PrefabPoolManager.Instance.HasLoadFailed);

            if (PrefabPoolManager.Instance.HasLoadFailed)
                yield break;

            m_GamePool = PrefabPoolManager.Instance.GetPool(bulletPrefab);
            bulletTimer = new FireTimer();
            bulletTimer.Start(0f);
            m_IsPoolReady = true;
        }

        private void Update()
        {
            if (!m_IsPoolReady || !m_IsFiring)
                return;

            bulletTimer.Advance(Time.deltaTime);

            if (!bulletTimer.IsDone())
                return;

            FireBullet();
            bulletTimer.Start(1f / profile.FirePattern.bulletsPerSecond);
        }

        public override void PrimaryFireStarted()
        {
            m_IsFiring = true;
        }

        public override void PrimaryFireEnded()
        {
            m_IsFiring = false;
        }

        private void FireBullet()
        {
            var bulletGO = m_GamePool.Pool.Get();

            if (!bulletGO.TryGetComponent(out IBullet bullet))
            {
                Debug.LogError("FAILED to Fire Bullet");
                m_GamePool.Pool.Release(bulletGO);
                return;
            }

            bullet.StartFire(launchTransform, profile.BulletSpeed, profile.BulletLife, ownerColliders);
        }
    }
}
