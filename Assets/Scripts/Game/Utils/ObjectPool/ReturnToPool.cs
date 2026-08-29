using System;
using Game.Utils;
using UnityEngine;
using UnityEngine.Pool;

namespace Game.Weapons
{
    public class ReturnToPool : MonoBehaviour, IReturnToPool<GameObject>
    {
        private IObjectPool<GameObject> m_Pool;
        public void SetPool(IObjectPool<GameObject> pool)
        {
            m_Pool = pool;
        }

        public void Return()
        {
            if (m_Pool == null)
                throw new InvalidOperationException();
            
            m_Pool.Release(gameObject);
        }
    }
}