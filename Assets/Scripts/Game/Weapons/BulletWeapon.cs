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
        private bool m_CouldAfford = true;
        private bool m_DryFireRaised;
        private PhysicsPose ownerPose;
        private int ownerCollisionGroup;
        private Energy energy;
        private float rechargeMultiplier = 1f;
        private float costMultiplier = 1f;

        public override float ProjectileSpeed => profile != null ? profile.BulletSpeed : 0f;

        public override float ProjectileLifetime => profile != null ? profile.BulletLife : 0f;

        // Bullets fly along the launch point's +X (see Bullet.StartFire).
        public override Vector2 FireDirection => launchTransform != null ? launchTransform.right : transform.right;

        // Bullets spawn at the launch point (see Bullet.StartFire).
        public override Vector2 MuzzlePosition => launchTransform != null ? launchTransform.position : transform.position;

        public override float Damage => profile != null ? profile.DamageAt(0f) : 0f;

        public override float DamageAfter(float flightSeconds) => profile != null ? profile.DamageAt(flightSeconds) : 0f;

        public override float AreaRadius => profile != null && profile.AreaDamage.IsEnabled ? profile.AreaDamage.radius : 0f;

        public override float AreaDamage => profile != null && profile.AreaDamage.IsEnabled ? profile.AreaDamage.damage : 0f;

        public override float Energy01 => energy != null ? energy.Energy01 : 1f;

        public override bool HasEnergyForShot => energy == null || energy.CanAfford;

        public override float ShotInterval => profile != null ? 1f / profile.FirePattern.bulletsPerSecond : 0f;

        public override float SecondsUntilReady => bulletTimer != null ? Mathf.Max(0f, bulletTimer.Remaining) : 0f;

        private void Awake()
        {
            ownerPose = GetComponentInParent<PhysicsPose>();
            var ownerRoot = ownerPose != null ? ownerPose.transform : transform.root;
            ownerCollisionGroup = BulletCollisionGroups.Assign(ownerRoot);
            energy = new Energy(profile != null ? profile.Energy : null);
            SetEnergyModifiers(rechargeMultiplier, costMultiplier);
        }

        // OnEnable, not Start: deactivating the ship stops the coroutine, so a ship switched off before the pool
        // loaded (bots are installed and toggled during spawn) must start waiting again when it comes back.
        private void OnEnable()
        {
            if (!m_IsPoolReady)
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
            energy.Tick(Time.deltaTime);
            var canAfford = energy.CanAfford;
            if (canAfford && !m_CouldAfford)
                RaiseRecharged();
            m_CouldAfford = canAfford;

            if (!m_IsPoolReady)
                return;

            // The shot spacing counts down whether or not the trigger is held, so a re-press can't fire early or late.
            bulletTimer.Advance(Time.deltaTime);

            if (!m_IsFiring || !bulletTimer.IsDone())
                return;

            if (!energy.TrySpend())
            {
                if (!m_DryFireRaised)
                {
                    m_DryFireRaised = true;
                    RaiseDryFired();
                }
                return;
            }

            m_DryFireRaised = false;
            FireBullet();
            RaiseFired();
            m_CouldAfford = energy.CanAfford;
            bulletTimer.Start(ShotInterval);
        }

        public override void ResetState()
        {
            m_IsFiring = false;
            energy.Refill();
            bulletTimer?.Start(0f);
        }

        public override bool TrySpendEnergy(float amount)
        {
            if (energy == null || !energy.TrySpend(amount))
                return energy == null;
            m_CouldAfford = energy.CanAfford;
            return true;
        }

        public override bool HasEnergy(float amount) => energy == null || energy.Max <= 0f || energy.Current >= amount;

        public override void SetEnergyModifiers(float rechargeMultiplier, float costMultiplier)
        {
            // Kept so values pushed before Awake still reach the energy.
            this.rechargeMultiplier = rechargeMultiplier;
            this.costMultiplier = costMultiplier;
            if (energy == null)
                return;
            energy.RechargeMultiplier = rechargeMultiplier;
            energy.CostMultiplier = costMultiplier;
        }

        public override void PrimaryFireStarted()
        {
            m_IsFiring = true;
            m_DryFireRaised = false;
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

            var owner = new BulletOwner(ownerPose != null ? ownerPose.body : default, ownerCollisionGroup,
                ownerPose != null ? ownerPose.gameObject : transform.root.gameObject);
            bullet.StartFire(launchTransform, profile, owner);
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
