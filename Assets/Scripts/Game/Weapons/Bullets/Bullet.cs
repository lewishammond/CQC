using System.Collections;
using Game.Utils.ObjectPools;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Game.Weapons
{
    public class Bullet : MonoBehaviour, IBullet
    {
        [SerializeField] private AssetReferenceGameObject explosionPrefab;
        [SerializeField] private float nonCollisionTime = 0.1f;
        [SerializeField] private Collider2D collider;
        [SerializeField] private ReturnToPool returnToPool;
        [SerializeField] private Transform bulletTransform;
        [SerializeField] private Rigidbody2D rb;

        private GameObjectPool pool;

        public void StartFire(Transform launchTransform, float speed, float lifeTime)
        {
            transform.SetPositionAndRotation(launchTransform.position, launchTransform.rotation);
            rb.linearVelocity = launchTransform.right * speed;
            StartCoroutine(DestroyAfterLifeTime(lifeTime));

            if (nonCollisionTime > 0f)
            {
                collider.enabled = false;
                StartCoroutine(EnableColliderAfterTime(nonCollisionTime));
            }
        }

        private IEnumerator EnableColliderAfterTime(float time)
        {
            yield return new WaitForSeconds(time);
            collider.enabled = true;
        }

        private IEnumerator DestroyAfterLifeTime(float time)
        {
            yield return new WaitForSeconds(time);
            returnToPool.Return();
        }

        private void OnCollisionEnter2D(Collision2D other)
        {
            pool ??= PrefabPoolManager.Instance.GetPool(explosionPrefab);
            pool.Pool.Get(out GameObject explosionVFX);
            var pt = other.GetContact(0).point;
            explosionVFX.transform.SetPositionAndRotation(pt, other.transform.rotation);
            returnToPool.Return();
        }
    }
}
