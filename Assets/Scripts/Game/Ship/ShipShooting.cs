using CQC.Game.Weapons;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Fires the ship's guns while its button (Primary Fire by default) is held, whoever is pressing it.
    /// </summary>
    [DefaultExecutionOrder(ExecutionOrder)]
    public class ShipShooting : ShipMechanic
    {
        [SerializeField] private Weapon[] weapons;

        public override string DisplayName => "Primary Fire";
        public override bool IsReady
        {
            get
            {
                if (!isActiveAndEnabled)
                    return false;
                foreach (var weapon in weapons) {
                    if (weapon is BulletWeapon bulletWeapon && !bulletWeapon.IsReady)
                        return false;
                }
                return weapons.Length > 0;
            }
        }

        /// <summary>The longest distance a shot travels, ignoring the ship's own velocity.</summary>
        public override float EffectiveRange
        {
            get
            {
                float range = 0f;
                foreach (var weapon in weapons) {
                    if (weapon is IProjectileWeaponInfo info)
                        range = Mathf.Max(range, info.ProjectileSpeed * info.ProjectileLifetime);
                }
                return range;
            }
        }

        public int WeaponCount => weapons.Length;
        public Weapon GetWeapon(int index) => weapons[index];

        /// <summary>The ballistics of the first projectile weapon, for leading targets.</summary>
        public bool TryGetProjectileInfo(out IProjectileWeaponInfo info)
        {
            foreach (var weapon in weapons) {
                if (weapon is IProjectileWeaponInfo projectile) {
                    info = projectile;
                    return true;
                }
            }
            info = null;
            return false;
        }

        protected override void OnPressed()
        {
            foreach (var weapon in weapons) {
                weapon.PrimaryFireStarted();
                weapon.PrimaryFirePerformed();
            }
        }

        protected override void OnReleased()
        {
            foreach (var weapon in weapons)
                weapon.PrimaryFireEnded();
        }
    }
}
