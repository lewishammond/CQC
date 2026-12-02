using System.Collections;
using CQC.Game.Physics;
using CQC.Game.Utils.ObjectPools;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Weapons
{
    public class Bullet : MonoBehaviour, IBullet, IProjectile, IProjectileInfo, PhysicsAreaCallbacks.IContactCallback
    {
        [SerializeField] private AssetReferenceGameObject explosionPrefab;
        [SerializeField, Tooltip("Per-surface impact sparks, dust and chips. Empty = only the blast, on every surface.")]
        private BulletImpactJuice impactJuice;
        [SerializeField] private PhysicsArea area;
        [SerializeField] private ReturnToPool returnToPool;
        [SerializeField] private Transform bulletTransform;
        [SerializeField] private PhysicsPose pose;

        private GameObjectPool pool;
        private PhysicsBody ownerBody;
        private bool isIgnoringOwner;
        private bool isReturnedToPool;
        private BulletWeaponProfile profile;
        private BulletOwner shooter;
        private float firedAt;
        private float lifetime;

        internal PhysicsShape Shape => area != null ? area.shape : default;
        internal PhysicsBody OwnerBody => ownerBody;

        /// <summary>Counts each firing of this pooled bullet, so a check made during an earlier flight can be told apart.</summary>
        internal int Flight { get; private set; }

        public Vector2 Position => pose != null && pose.body.isValid ? pose.body.position : (Vector2)transform.position;
        public Vector2 Velocity => pose != null && pose.body.isValid ? pose.body.linearVelocity : Vector2.zero;
        public GameObject Owner => shooter.Instigator;
        public float Damage => profile != null ? profile.DamageAt(Time.time - firedAt) : 0f;
        public float AreaRadius => profile != null && profile.AreaDamage != null && profile.AreaDamage.IsEnabled ? profile.AreaDamage.radius : 0f;
        public float SecondsLeft => Mathf.Max(0f, firedAt + lifetime - Time.time);

        public void StartFire(Transform launchTransform, BulletWeaponProfile weaponProfile, BulletOwner owner)
        {
            StartFire(launchTransform, weaponProfile.BulletSpeed, weaponProfile.BulletLife, owner);
            profile = weaponProfile;
        }

        public void StartFire(Transform launchTransform, float speed, float lifeTime, BulletOwner owner)
        {
            StopAllCoroutines();
            Flight++;
            isReturnedToPool = false;
            RestoreOwnerCollisions();
            profile = null;
            shooter = owner;
            firedAt = Time.time;
            lifetime = lifeTime;
            LiveProjectiles.Add(this);

            transform.SetPositionAndRotation(launchTransform.position, launchTransform.rotation);
            PhysicsBody body = pose.body;
            body.transform = new PhysicsTransform(launchTransform.position, new PhysicsRotate(launchTransform.rotation, body.world.transformPlane));
            IgnoreOwnerCollisions(owner);
            Vector2 inheritedVelocity = owner.Body.isValid ? owner.Body.linearVelocity : Vector2.zero;
            body.linearVelocity = (Vector2)launchTransform.right * speed + inheritedVelocity;
            StartCoroutine(DestroyAfterLifeTime(lifeTime));
        }

        private void IgnoreOwnerCollisions(BulletOwner owner)
        {
            if (!owner.Body.isValid)
                return;

            ownerBody = owner.Body;
            isIgnoringOwner = true;
            SetCollisionGroup(owner.CollisionGroup);
            BulletPhysicsSystem.TrackOwnerOverlap(this);
        }

        internal void RestoreOwnerCollisions()
        {
            if (!isIgnoringOwner)
                return;

            isIgnoringOwner = false;
            ownerBody = default;
            SetCollisionGroup(0);
            BulletPhysicsSystem.StopTrackingOwnerOverlap(this);
        }

        private void SetCollisionGroup(int group)
        {
            if (area == null)
                return;

            foreach (PhysicsShape shape in area)
            {
                PhysicsShape.ContactFilter contactFilter = shape.contactFilter;
                contactFilter.groupIndex = group;
                shape.contactFilter = contactFilter;
            }
        }

        private IEnumerator DestroyAfterLifeTime(float time)
        {
            yield return new WaitForSeconds(time);
            if (!isReturnedToPool)
                ProjectileEvents.RaiseExpired(Position, shooter.Instigator, gameObject);
            ReturnToPoolOnce();
        }

        public void OnContactBegin2D(PhysicsAreaCallbacks.ContactBeginEvent beginEvent)
        {
            if (isReturnedToPool || !beginEvent.beginEvent.shapeA.isValid || !beginEvent.beginEvent.shapeB.isValid)
                return;

            PhysicsArea other = beginEvent.areaA == area ? beginEvent.areaB : beginEvent.areaA;
            if (!PhysicsContacts2D.TryGetFirstPoint(beginEvent.beginEvent, out Vector2 point, out _))
                point = transform.position;

            Transform otherTransform = other == null ? transform
                : other.resolvedPose != null ? other.resolvedPose.transform
                : other.transform;

            // The struck body took the direct hit, so splash skips it and it never blocks the splash's line of sight.
            PhysicsBody bodyA = beginEvent.beginEvent.shapeA.body;
            PhysicsBody struck = bodyA == pose.body ? beginEvent.beginEvent.shapeB.body : bodyA;
            var receiver = otherTransform.GetComponentInParent<ImpactReceiver>();
            var hitDamage = Damage;
            Vector2 normalAToB = PhysicsContacts2D.TryGetFirstPoint(beginEvent.beginEvent, out _, out Vector2 n) ? n : Vector2.zero;
            Vector2 normalIntoReceiver = beginEvent.areaA == area ? normalAToB : -normalAToB;
            // Read before the hit lands: the shot that breaks a shield still struck the shield.
            ImpactSurface surface = receiver != null ? receiver.Surface : ImpactSurface.Solid;
            Vector2 outward = normalIntoReceiver.sqrMagnitude > 1e-4f ? -normalIntoReceiver : -Velocity;
            if (receiver != null)
            {
                receiver.ReportBulletHit(point, normalIntoReceiver, pose.body.linearVelocity, hitDamage, shooter.Instigator);
            }

            ProjectileEvents.RaiseHit(new ProjectileHit(point, shooter.Instigator, otherTransform.gameObject, receiver != null, hitDamage, gameObject, surface));

            if (profile != null)
                AreaDamage.Apply(profile.AreaDamage, point, shooter.Instigator, shooter.Body, struck);

            if (impactJuice != null)
                impactJuice.Play(surface, point, outward, hitDamage);

            if (impactJuice == null || impactJuice.ShowsBlast(surface))
            {
                pool ??= PrefabPoolManager.Instance.GetPool(explosionPrefab);
                pool.Pool.Get(out GameObject explosionVFX);
                // The blast's up axis faces out of the struck surface, so its sparks spray back towards the shooter.
                Quaternion facing = normalIntoReceiver.sqrMagnitude > 1e-4f
                    ? Quaternion.LookRotation(Vector3.forward, -normalIntoReceiver)
                    : otherTransform.rotation;
                explosionVFX.transform.SetPositionAndRotation(point, facing);
            }

            isReturnedToPool = true;
            LiveProjectiles.Remove(this);
            BulletPhysicsSystem.ReturnAfterCallbacks(this);
        }

        public void OnContactEnd2D(PhysicsAreaCallbacks.ContactEndEvent endEvent)
        {
        }

        internal void CompleteDeferredReturn()
        {
            returnToPool.Return();
        }

        private void ReturnToPoolOnce()
        {
            if (isReturnedToPool)
                return;

            isReturnedToPool = true;
            LiveProjectiles.Remove(this);
            returnToPool.Return();
        }

        private void OnDisable()
        {
            LiveProjectiles.Remove(this);
            PhysicsBody body = pose != null ? pose.body : default;
            if (body.isValid)
            {
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
            }

            RestoreOwnerCollisions();
        }
    }
}
