using UnityEngine;
using UnityEngine.Pool;

namespace Game.Weapons
{
    public class BulletReturnToPool : MonoBehaviour
    {
        private IObjectPool<GameObject> m_Pool;
        public void SetPool(IObjectPool<GameObject> pool)
        {
            m_Pool = pool;
        }
    }
}