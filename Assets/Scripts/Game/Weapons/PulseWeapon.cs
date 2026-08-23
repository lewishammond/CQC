using System;
using UnityEngine;

namespace Game.Weapons
{
    public class PulseWeapon : Weapon
    {
        [SerializeField] private GameObject bulletPrefab;

        private BulletObjectPool m_BulletPool;
        
        private void Awake()
        {
            BulletPoolManager.Instance.GetOrCreatePoolFor(bulletPrefab, out m_BulletPool);
        }

        public override void PrimaryFireStarted()
        {
            var bulletGO = m_BulletPool.Pool.Get();
            if (!bulletGO.TryGetComponent(out IBullet bullet))
                throw new InvalidOperationException("No Bullet Component!");
            
            get the bullet moving
        }

        public override void PrimaryFireEnded()
        {
            
        }
    }
}