using UnityEngine;

namespace CQC.Game.Weapons
{
    public interface IBullet
    {
        /// <summary>Fires a bullet that deals no damage.</summary>
        public void StartFire(Transform transform, float speed, float lifeTime, BulletOwner owner);

        /// <summary>Fires a bullet with <paramref name="profile"/>'s speed, lifetime and damage.</summary>
        public void StartFire(Transform transform, BulletWeaponProfile profile, BulletOwner owner);
    }
}
