using CQC.Game.Utils.ObjectPools;
using CQC.Game.Utils.Timers;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Weapons
{
    public class BulletWeapon : Weapon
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
        private PhysicsPose ownerPose;
        private int ownerCollisionGroup;

        public override float ProjectileSpeed => profile != null ? profile.BulletSpeed : 0f;

        public override float ProjectileLifetime => profile != null ? profile.BulletLife : 0f;

        // Bullets fly along the launch point's +X (see Bullet.StartFire).
        public override Vector2 FireDirection => launchTransform != null ? launchTransform.right : transform.right;

        // Bullets spawn at the launch point (see Bullet.StartFire).
        public override Vector2 MuzzlePosition => launchTransform != null ? launchTransform.position : transform.position;

        private void Awake()
        {
            ownerPose = GetComponentInParent<PhysicsPose>();
            var ownerRoot = ownerPose != null ? ownerPose.transform : transform.root;
            ownerCollisionGroup = BulletCollisionGroups.Assign(ownerRoot);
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
            bulletTimer = new CountdownTimer();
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
