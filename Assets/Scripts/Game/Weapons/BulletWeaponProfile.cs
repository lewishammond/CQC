using UnityEngine;

namespace CQC.Game.Weapons
{
    [CreateAssetMenu(fileName = "Weapon Profile", menuName = "CQC/Ship/Weapon Profile", order = -975)]
    public class BulletWeaponProfile : ScriptableObject
    {
        [Header("Fire Pattern")]
        [SerializeField] private FirePatternData firePattern;
        public FirePatternData FirePattern => firePattern;

        [Header("Bullet")]
        [SerializeField, Min(0f)] private float bulletSpeed;
        public float BulletSpeed => bulletSpeed;

        [SerializeField, Min(0.01f)] private float bulletLifetime;
        public float BulletLife => bulletLifetime;
    }
}
