using CQC.Game.Lifecycle;
using CQC.Game.Weapons;
using UnityEngine;

namespace CQC.Game.Ship
{
    public class ShipShooting : MonoBehaviour, IShipArmament, IRespawnable
    {
        [SerializeField] private ShipInput input;

        [SerializeField] private Weapon[] weapons;

        private IShipControlSource m_Source;
        private ShipStatModifiers m_Stats;
        private bool m_Firing;

        /// <summary>Where fire commands come from. Defaults to the ship's <see cref="ShipInput"/>.</summary>
        public IShipControlSource ControlSource
        {
            get => ShipControlSources.IsAlive(m_Source) ? m_Source : input;
            set
            {
                // Release the trigger so a held shot doesn't carry over to the new pilot.
                SetFiring(false);
                m_Source = value;
            }
        }

        public float PrimaryProjectileSpeed => PrimaryWeapon != null ? PrimaryWeapon.ProjectileSpeed : 0f;

        public float PrimaryProjectileLifetime => PrimaryWeapon != null ? PrimaryWeapon.ProjectileLifetime : 0f;

        public Vector2 PrimaryFireDirection => PrimaryWeapon != null ? PrimaryWeapon.FireDirection : (Vector2)transform.up;

        public Vector2 PrimaryMuzzlePosition => PrimaryWeapon != null ? PrimaryWeapon.MuzzlePosition : (Vector2)transform.position;

        public float PrimaryDamageAfter(float flightSeconds) => PrimaryWeapon != null ? PrimaryWeapon.DamageAfter(flightSeconds) : 0f;

        public float PrimaryAreaRadius => PrimaryWeapon != null ? PrimaryWeapon.AreaRadius : 0f;

        public float PrimaryAreaDamage => PrimaryWeapon != null ? PrimaryWeapon.AreaDamage : 0f;

        /// <summary>Spends from the shared energy pool (shots and dashes both draw on it). False when there isn't enough.</summary>
        public bool TrySpendEnergy(float amount) => PrimaryWeapon == null || PrimaryWeapon.TrySpendEnergy(amount);

        /// <summary>Whether the shared energy pool holds at least <paramref name="amount"/>.</summary>
        public bool HasEnergy(float amount) => PrimaryWeapon == null || PrimaryWeapon.HasEnergy(amount);

        public float PrimaryEnergy01 => PrimaryWeapon != null ? PrimaryWeapon.Energy01 : 0f;

        public bool PrimaryHasEnergyForShot => PrimaryWeapon != null && PrimaryWeapon.HasEnergyForShot;

        public float PrimaryShotInterval => PrimaryWeapon != null ? PrimaryWeapon.ShotInterval : 0f;

        public float PrimarySecondsUntilReady => PrimaryWeapon != null ? PrimaryWeapon.SecondsUntilReady : 0f;

        private Weapon PrimaryWeapon => weapons != null && weapons.Length > 0 ? weapons[0] : null;

        private void Awake()
        {
            m_Stats = GetComponentInParent<ShipStatModifiers>();
        }

        private void OnEnable()
        {
            if (m_Stats == null)
                return;
            m_Stats.Changed += PushChargeModifiers;
            PushChargeModifiers();
        }

        private void Update()
        {
            IShipControlSource source = ControlSource;
            SetFiring(source != null && source.Read().PrimaryFire);
        }

        private void OnDisable()
        {
            SetFiring(false);
            if (m_Stats != null)
                m_Stats.Changed -= PushChargeModifiers;
        }

        // Weapon-energy buffs reach every weapon's charge.
        private void PushChargeModifiers()
        {
            if (weapons == null)
                return;
            float recharge = m_Stats.Get(ShipStat.EnergyRechargeRate, 1f);
            float cost = m_Stats.Get(ShipStat.EnergyShotCost, 1f);
            foreach (var weapon in weapons)
            {
                if (weapon != null)
                    weapon.SetEnergyModifiers(recharge, cost);
            }
        }

        void IRespawnable.OnDied() => SetFiring(false);

        void IRespawnable.OnRespawned()
        {
            if (weapons == null)
                return;
            foreach (var weapon in weapons)
            {
                if (weapon != null)
                    weapon.ResetState();
            }
        }

        private void SetFiring(bool firing)
        {
            if (firing == m_Firing || weapons == null)
                return;

            m_Firing = firing;
            foreach (var weapon in weapons)
            {
                if (firing)
                {
                    weapon.PrimaryFireStarted();
                    weapon.PrimaryFirePerformed();
                }
                else
                {
                    weapon.PrimaryFireEnded();
                }
            }
        }
    }
}
