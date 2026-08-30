using UnityEngine;
using UnityEngine.Pool;

namespace CQC.Game.Utils.ObjectPools
{
    public interface IReturnToPool<T> where T : class
    {
        public void SetPool(IObjectPool<T> pool);
        public void Return();
    }
}
