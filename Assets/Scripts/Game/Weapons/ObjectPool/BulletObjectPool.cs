using System;
using UnityEngine;
using UnityEngine.Pool;

namespace Game.Weapons
{
    public class BulletObjectPool : MonoBehaviour
    {
        internal GameObject bulletPrefab;
        
        private const int k_MaxCapacity = 200;
        private const int k_InitialCreation = 50;
        
        private IObjectPool<GameObject> m_Pool;
        public IObjectPool<GameObject> Pool
        {
            get
            {
                m_Pool ??= new ObjectPool<GameObject>(OnCreate, OnTake, OnReturned, OnPoolDestroy,
                    maxSize: k_MaxCapacity, defaultCapacity: k_InitialCreation);

                return m_Pool;
            }
        }

        private Transform m_PoolInactiveTransform;
        private void Start()
        {
            m_PoolInactiveTransform = new GameObject("PoolTransform").transform;
            m_PoolInactiveTransform.SetParent(transform);
        }

        private void OnPoolDestroy(GameObject obj)
        {
            Destroy(obj);
        }

        private void OnReturned(GameObject obj)
        {
            obj.SetActive(false);
            obj.transform.SetParent(m_PoolInactiveTransform);
        }

        private void OnTake(GameObject obj)
        {
            obj.SetActive(true);
            obj.transform.SetParent(null);
        }

        private GameObject OnCreate()
        {
            var go = Instantiate(bulletPrefab, m_PoolInactiveTransform, true);
            go.SetActive(false);
            return go;
        }
    }
}