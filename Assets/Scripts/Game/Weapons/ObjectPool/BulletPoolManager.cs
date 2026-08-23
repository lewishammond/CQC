using System;
using UnityEngine;
using System.Collections.Generic;

namespace Game.Weapons
{
    public class BulletPoolManager : MonoBehaviour
    {
        private static BulletPoolManager s_instance;
        public static BulletPoolManager Instance
        {
            get
            {
                if (s_instance) 
                    return s_instance;
                
                s_instance = new GameObject().AddComponent<BulletPoolManager>();
                s_instance.name = s_instance.GetType().ToString();
                return s_instance;
            }
        }

        private Dictionary<GameObject, BulletObjectPool> m_Pools = new Dictionary<GameObject, BulletObjectPool>();

        public void GetOrCreatePoolFor(GameObject bulletPrefab, out BulletObjectPool pool)
        {
            if (bulletPrefab == null)
                throw new NullReferenceException("No Pool for Null Prefab!");
            
            if (m_Pools.TryGetValue(bulletPrefab, out pool))
                return;

            var newPool = new GameObject($"Pool {bulletPrefab.name}", typeof(BulletObjectPool));
            if (!newPool.TryGetComponent(out pool))
                throw new InvalidOperationException();

            pool.bulletPrefab = bulletPrefab;
            m_Pools.Add(bulletPrefab, pool);
        }
    }
}