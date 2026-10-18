using System.Collections;
using CQC.Game.Physics;
using CQC.Game.Utils.ObjectPools;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Weapons
{
    public class Bullet : MonoBehaviour, IBullet, IProjectile, PhysicsAreaCallbacks.IContactCallback
    {
        [SerializeField] private AssetReferenceGameObject explosionPrefab;
        [SerializeField] private PhysicsArea area;
        [SerializeField] private ReturnToPool returnToPool;
        [SerializeField] private Transform bulletTransform;
        [SerializeField] private PhysicsPose pose;

        private GameObjectPool pool;
        private PhysicsBody ownerBody;
        private bool isIgnoringOwner;
        private bool isReturnedToPool;

        internal PhysicsShape Shape => area != null ? area.shape : default;
        internal PhysicsBody OwnerBody => ownerBody;

        public void StartFire(Transform launchTransform, float speed, float lifeTime, BulletOwner owner)
        {
            StopAllCoroutines();
            isReturnedToPool = false;
            RestoreOwnerCollisions();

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
            ReturnToPoolOnce();
        }

        public void OnContactBegin2D(PhysicsAreaCallbacks.ContactBeginEvent beginEvent)
        {
            if (isReturnedToPool)
                return;

            PhysicsArea other = beginEvent.areaA == area ? beginEvent.areaB : beginEvent.areaA;
            if (!PhysicsContacts2D.TryGetFirstPoint(beginEvent.beginEvent, out Vector2 point, out _))
                point = transform.position;

            Transform otherTransform = other == null ? transform
                : other.resolvedPose != null ? other.resolvedPose.transform
                : other.transform;

            if (otherTransform.GetComponentInParent<ImpactReceiver>() is { } receiver)
            {
                Vector2 normalAToB = PhysicsContacts2D.TryGetFirstPoint(beginEvent.beginEvent, out _, out Vector2 n) ? n : Vector2.zero;
                Vector2 normalIntoReceiver = beginEvent.areaA == area ? normalAToB : -normalAToB;
                receiver.ReportBulletHit(point, normalIntoReceiver, pose.body.linearVelocity);
            }

            pool ??= PrefabPoolManager.Instance.GetPool(explosionPrefab);
            pool.Pool.Get(out GameObject explosionVFX);
            explosionVFX.transform.SetPositionAndRotation(point, otherTransform.rotation);

            isReturnedToPool = true;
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
            returnToPool.Return();
        }

        private void OnDisable()
        {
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
