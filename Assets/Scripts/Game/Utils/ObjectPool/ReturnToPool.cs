using System;
using CQC.Game.Utils;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;
using UnityEngine.Pool;

namespace CQC.Game.Utils.ObjectPools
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
