using System.Collections;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Weapons
{
    public class Bullet : MonoBehaviour, IBullet
    {
        [SerializeField] private AssetReferenceGameObject explosionPrefab;
        [SerializeField] private Collider2D collider;
        [SerializeField] private ReturnToPool returnToPool;
        [SerializeField] private Transform bulletTransform;
        [SerializeField] private Rigidbody2D rb;

        private GameObjectPool pool;
        private Collider2D[] ignoredOwnerColliders;
        private bool isReturnedToPool;

        private void Awake()
        {
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        public void StartFire(Transform launchTransform, float speed, float lifeTime, Collider2D[] ownerColliders)
        {
            StopAllCoroutines();
            isReturnedToPool = false;
            RestoreOwnerCollisions();

            transform.SetPositionAndRotation(launchTransform.position, launchTransform.rotation);
            IgnoreOwnerCollisions(ownerColliders);
            rb.linearVelocity = launchTransform.right * speed;
            StartCoroutine(RestoreOwnerCollisionsAfterClear());
            StartCoroutine(DestroyAfterLifeTime(lifeTime));
        }

        private void IgnoreOwnerCollisions(Collider2D[] ownerColliders)
        {
            ignoredOwnerColliders = ownerColliders;

            if (ignoredOwnerColliders == null)
                return;

            foreach (var ownerCollider in ignoredOwnerColliders)
            {
                if (ownerCollider != null)
                    Physics2D.IgnoreCollision(collider, ownerCollider, true);
            }
        }

        private void RestoreOwnerCollisions()
        {
            if (ignoredOwnerColliders == null)
                return;

            foreach (var ownerCollider in ignoredOwnerColliders)
            {
                if (ownerCollider != null)
                    Physics2D.IgnoreCollision(collider, ownerCollider, false);
            }

            ignoredOwnerColliders = null;
        }

        private IEnumerator RestoreOwnerCollisionsAfterClear()
        {
            yield return new WaitForFixedUpdate();

            while (IsOverlappingOwner())
                yield return new WaitForFixedUpdate();

            RestoreOwnerCollisions();
        }

        private bool IsOverlappingOwner()
        {
            if (ignoredOwnerColliders == null)
                return false;

            foreach (var ownerCollider in ignoredOwnerColliders)
            {
                if (ownerCollider != null && ownerCollider.enabled && collider.Distance(ownerCollider).isOverlapped)
                    return true;
            }

            return false;
        }

        private IEnumerator DestroyAfterLifeTime(float time)
        {
            yield return new WaitForSeconds(time);
            ReturnToPoolOnce();
        }

        private void OnCollisionEnter2D(Collision2D other)
        {
            pool ??= PrefabPoolManager.Instance.GetPool(explosionPrefab);
            pool.Pool.Get(out GameObject explosionVFX);
            var pt = other.GetContact(0).point;
            explosionVFX.transform.SetPositionAndRotation(pt, other.transform.rotation);
            ReturnToPoolOnce();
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
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            RestoreOwnerCollisions();
        }
    }
}
