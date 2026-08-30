using System.Numerics;
using UnityEngine;

namespace Game.Weapons
{
    public interface IBullet
    {
        public void StartFire(Transform transform, float speed, float lifeTime, Collider2D[] ownerColliders);
    }
}
