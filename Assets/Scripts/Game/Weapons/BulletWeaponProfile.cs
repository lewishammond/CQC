using UnityEngine;
using UnityEngine.Serialization;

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

        [Header("Damage")]
        [Tooltip("Damage a direct hit deals, before falloff and the target's resistances.")]
        [SerializeField, Min(0f)] private float damage = 3f;
        public float Damage => damage;

        [Tooltip("Damage multiplier over the bullet's life: x = 0 when fired to 1 when it expires.")]
        [SerializeField] private AnimationCurve damageOverLifetime = AnimationCurve.Linear(0f, 1f, 1f, 0.5f);

        [Tooltip("Splash damage around the impact point. Leave the radius at 0 for a direct-contact weapon.")]
        [SerializeField] private AreaDamageData areaDamage = new();
        public AreaDamageData AreaDamage => areaDamage;

        [Header("Energy")]
        [FormerlySerializedAs("charge")]
        [SerializeField] private EnergyData energy = new();
        public EnergyData Energy => energy;

        /// <summary>Damage multiplier for a bullet <paramref name="age"/> seconds into its life.</summary>
        public float DamageScaleAt(float age)
        {
            if (damageOverLifetime == null || damageOverLifetime.length == 0)
                return 1f;
            return Mathf.Max(0f, damageOverLifetime.Evaluate(bulletLifetime > 0f ? Mathf.Clamp01(age / bulletLifetime) : 0f));
        }

        /// <summary>Direct-hit damage from a bullet <paramref name="age"/> seconds into its life.</summary>
        public float DamageAt(float age) => damage * DamageScaleAt(age);
    }
}
