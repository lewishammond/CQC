using CQC.Game.Utils.ObjectPools;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Weapons
{
    public class BulletWeapon : Weapon, IProjectileWeaponInfo
    {
        [SerializeField] private Transform launchTransform;
        [SerializeField] private BulletWeaponProfile profile;
        [SerializeField] private AssetReferenceGameObject bulletPrefab;

        private const float GizmoDirectionLength = 1f;
        private const float GizmoArrowHeadLength = 0.2f;
        private const float GizmoArrowHeadAngle = 25f;

        private GameObjectPool m_GamePool;
        private ITimer bulletTimer;
        private bool m_IsFiring;
        private bool m_IsPoolReady;
        private Coroutine m_PoolWait;
        private PhysicsPose ownerPose;
        private int ownerCollisionGroup;

        public float ProjectileSpeed => profile != null ? profile.BulletSpeed : 0f;
        public float ProjectileLifetime => profile != null ? profile.BulletLife : 0f;
        public float ShotsPerSecond => profile != null ? profile.FirePattern.bulletsPerSecond : 0f;
        public Transform Muzzle => launchTransform != null ? launchTransform : transform;
        public bool InheritsOwnerVelocity => true;
        /// <summary>Whether the bullet pool has loaded and the weapon can fire.</summary>
        public bool IsReady => m_IsPoolReady;

        private void Awake()
        {
            ownerPose = GetComponentInParent<PhysicsPose>();
            var ownerRoot = ownerPose != null ? ownerPose.transform : transform.root;
            ownerCollisionGroup = BulletCollisionGroups.Assign(ownerRoot);
        }

        // Waits from OnEnable, not Start: deactivating the ship (e.g. while it's being spawned) kills the coroutine, and
        // Start never runs again, which left the weapon unable to fire for the rest of the match.
        private void OnEnable()
        {
            if (!m_IsPoolReady && m_PoolWait == null)
                m_PoolWait = StartCoroutine(WaitForPool());
        }

        private void OnDisable()
        {
            if (m_PoolWait != null)
                StopCoroutine(m_PoolWait);
            m_PoolWait = null;
        }

        private System.Collections.IEnumerator WaitForPool()
        {
            yield return null;
            yield return new WaitUntil(() => PrefabPoolManager.Instance.IsLoaded || PrefabPoolManager.Instance.HasLoadFailed);

            if (PrefabPoolManager.Instance.HasLoadFailed)
            {
                m_PoolWait = null;
                yield break;
            }

            m_GamePool = PrefabPoolManager.Instance.GetPool(bulletPrefab);
            bulletTimer = new FireTimer();
            bulletTimer.Start(0f);
            m_IsPoolReady = true;
            m_PoolWait = null;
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

            var owner = new BulletOwner(ownerPose != null ? ownerPose.body : default, ownerCollisionGroup);
            bullet.StartFire(launchTransform, profile.BulletSpeed, profile.BulletLife, owner);
        }

        private void OnDrawGizmosSelected()
        {
            if (launchTransform == null)
                return;

            var shootPoint = launchTransform.position;
            var direction = launchTransform.right;
            var directionEnd = shootPoint + direction * GizmoDirectionLength;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(shootPoint, 0.08f);
            Gizmos.DrawLine(shootPoint, directionEnd);

            var arrowHeadDirection = Quaternion.AngleAxis(GizmoArrowHeadAngle, Vector3.forward) * -direction;
            Gizmos.DrawLine(directionEnd, directionEnd + arrowHeadDirection * GizmoArrowHeadLength);

            arrowHeadDirection = Quaternion.AngleAxis(-GizmoArrowHeadAngle, Vector3.forward) * -direction;
            Gizmos.DrawLine(directionEnd, directionEnd + arrowHeadDirection * GizmoArrowHeadLength);
        }
    }
}
