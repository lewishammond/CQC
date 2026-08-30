using UnityEngine.Pool;

namespace CQC.Game.Utils
{
    public static class IObjectPoolExtensions
    {
        public static void PreWarm<T>(this IObjectPool<T> pool, int count) where T : class
        {
            T[] obj = new T[count];
            for (int i = 0; i < count; i++)
            {
                obj[i] = pool.Get();
            }

            for (int i = 0; i < count; i++)
            {
                pool.Release(obj[i]);
            }
        }
    }
}
