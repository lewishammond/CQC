using System;
using CQC.Game.Lifecycle;
using CQC.Game.Physics;
using CQC.Game.Teams;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Ship health driven by a <see cref="ShipDamageProfile"/>: wall and ram hits deal speed-based damage, a hard enough
    /// crash explodes the ship outright, and health regenerates after a quiet spell. Bullets and explosions hit the
    /// <see cref="Shield"/> first and only the overflow reaches the hull.
    /// </summary>
    public partial class ShipHealth : MonoBehaviour, IRespawnable, IImpactSurface
    {
        [SerializeField] private ShipDamageProfile profile;
        [SerializeField] private ImpactReceiver impactReceiver;

        private float invulnerableUntil;
        private float crashGraceUntil;
        private float lastDamageTime;
        private ShipShield m_Shield;
        private ShipStatModifiers m_Stats;

        public event Action<HealthChanged> HealthChanged;
        
        /// <summary>Raised for every hit that cost health: amount after resistance, where it landed and what caused it.</summary>
        public event Action<ShipDamage> Damaged;

        /// <summary>Raised once when health runs out; <c>true</c> when a single critical hit caused it.</summary>
        public event Action<bool> Exploded;

        /// <summary>Raised for every hit the shield soaked, before any overflow reaches the hull: <see cref="ShipDamage.Amount"/>
        /// is the charge lost and <see cref="ShipDamage.Shielded"/> is set.</summary>
        public event Action<ShipDamage> ShieldDamaged;

        /// <summary>Raised when a hit empties the shield and it goes offline to recharge.</summary>
        public event Action ShieldBroken;

        /// <summary>Raised when a broken shield has fully recharged and is back online.</summary>
        public event Action ShieldRestored;

        /// <summary>Shield charge and state. Read it each frame for bars; the events above mark the moments.</summary>
        public ShipShield Shield => m_Shield ??= new ShipShield(profile, GetComponentInParent<ShipStatModifiers>());

        public ShipDamageProfile Profile => profile;

        /// <summary>A shot landing now strikes the shield while it holds charge, otherwise the hull.</summary>
        ImpactSurface IImpactSurface.Surface => Shield.IsOnline && Shield.Charge > 0f ? ImpactSurface.Shield : ImpactSurface.Hull;
        private float m_Current;

        public float Current
        {
            get => m_Current;
            private set
            {
                float prev = m_Current;
                m_Current = value;
                
                HealthChanged?.Invoke(new HealthChanged(prev, m_Current, Max));
            }
        }

        public float Current01 => Current / Max;
        public float Max => profile != null ? profile.startingHealth : 0f;
        public float Normalized => Max > 0f ? Current / Max : 0f;
        public bool IsDead { get; private set; }

        /// <summary>Ignoring all damage, e.g. spawn protection from <see cref="GrantInvulnerability"/>.</summary>
        public bool IsInvulnerable => Time.time < invulnerableUntil;

        /// <summary>Seconds of <see cref="IsInvulnerable"/> left; 0 when the ship can be hurt.</summary>
        public float InvulnerableFor => Mathf.Max(0f, invulnerableUntil - Time.time);

        private void Awake()
        {
            m_Stats = GetComponentInParent<ShipStatModifiers>();
            ResetHealth();
        }

        private void OnEnable()
        {
            impactReceiver.OnImpact.AddListener(OnImpact);
            impactReceiver.SurfaceProvider = this;
            RegisterDebugMenu();
        }

        private void OnDisable()
        {
            impactReceiver.OnImpact.RemoveListener(OnImpact);
            if (ReferenceEquals(impactReceiver.SurfaceProvider, this))
                impactReceiver.SurfaceProvider = null;
            UnregisterDebugMenu();
        }

        partial void RegisterDebugMenu();
        partial void UnregisterDebugMenu();

        private void Update()
        {
            if (IsDead || profile == null)
                return;

            if (Shield.Tick(Time.deltaTime, Time.time))
                ShieldRestored?.Invoke();

            if (Current >= Max)
                return;

            // The profile's regen waits for a quiet spell; buffed regen (a heal power-up) works straight away.
            float regen = Time.time - lastDamageTime >= profile.regenDelay ? profile.regenPerSecond : 0f;
            if (m_Stats != null)
                regen += m_Stats.Get(ShipStat.HullRegenPerSecond, 0f);
            if (regen <= 0f)
                return;

            Current = Mathf.Min(Max, Current + regen * Time.deltaTime);
        }

        /// <summary>Back to full health and alive.</summary>
        public void ResetHealth()
        {
            Current = Max;
            Shield.Reset();
            IsDead = false;
            invulnerableUntil = 0f;
            crashGraceUntil = 0f;
            lastDamageTime = float.NegativeInfinity;
        }

        /// <summary>Ignores all damage for <paramref name="seconds"/>, e.g. spawn protection. Never shortens a longer window.</summary>
        public void GrantInvulnerability(float seconds)
        {
            invulnerableUntil = Mathf.Max(invulnerableUntil, Time.time + seconds);
        }

        void IRespawnable.OnDied()
        {
        }

        void IRespawnable.OnRespawned() => ResetHealth();

        /// <summary>Deals <paramref name="rawDamage"/> before resistance and source multipliers, e.g. from a weapon.</summary>
        public void ApplyDamage(float rawDamage, ImpactSource source) =>
            ApplyDamage(rawDamage, source, transform.position, Vector2.zero);

        /// <summary>As <see cref="ApplyDamage(float, ImpactSource)"/>, landing at <paramref name="point"/> and pushing along
        /// <paramref name="direction"/> (away from the attacker), caused by <paramref name="instigator"/> when known.</summary>
        public void ApplyDamage(float rawDamage, ImpactSource source, Vector2 point, Vector2 direction, GameObject instigator = null)
        {
            if (profile == null)
                return;
            TakeDamage(ShipDamageModel.WeaponDamage(profile, rawDamage, source), source, critical: false, point, direction, instigator);
        }

        /// <summary>
        /// The wall-impact speed that would cost this ship <paramref name="damage"/> health (after resistance), never
        /// reaching a one-hit kill. Infinity when walls deal no damage. For pilots deciding how hard they may brush past
        /// a rock.
        /// </summary>
        public float ImpactSpeedForDamage(float damage)
        {
            if (profile == null)
                return float.PositiveInfinity;
            float raw = Mathf.Max(0f, damage) / Mathf.Max(0.01f, 1f - profile.damageResistance);
            float speed = ShipDamageModel.SpeedForDamage(profile, raw);
            if (profile.criticalWallDamage > 0f)
                speed = Mathf.Min(speed, ShipDamageModel.SpeedForDamage(profile, profile.criticalWallDamage) * 0.95f);
            return speed;
        }

        /// <summary>Health plus shield charge a weapon hit of <paramref name="rawDamage"/> would cost right now: 0 while dead or
        /// invulnerable.</summary>
        public float PreviewDamage(float rawDamage, ImpactSource source)
        {
            if (profile == null || IsDead || IsInvulnerable || rawDamage <= 0f)
                return 0f;
            float damage = ShipDamageModel.WeaponDamage(profile, rawDamage, source);
            float absorbed = Shield.IsOnline ? Mathf.Min(damage, Shield.Charge) : 0f;
            return absorbed + Mathf.Min(Current, ShipDamageModel.Resist(profile, damage - absorbed));
        }

        /// <summary>Destroys the ship outright, ignoring invulnerability, shield and resistance. Used by rules such as the
        /// arena's out-of-bounds self-destruct; a null <paramref name="instigator"/> counts as a death with no killer.</summary>
        public void Kill(ImpactSource source, GameObject instigator = null)
        {
            if (profile == null || IsDead)
                return;
            invulnerableUntil = 0f;
            crashGraceUntil = 0f;
            TakeDamage(Max, source, critical: true, transform.position, Vector2.zero, instigator);
        }

        private void OnImpact(ImpactInfo impactInfo)
        {
            if (profile == null)
                return;

            // Weapon hits carry their own damage; walls and rams deal damage by impact speed.
            if (ShipDamageModel.IsWeapon(impactInfo.Source))
            {
                ApplyDamage(impactInfo.Damage, impactInfo.Source, impactInfo.Point, impactInfo.Normal, impactInfo.Instigator);
                return;
            }

            float raw = ShipDamageModel.ImpactDamage(profile, impactInfo);
            TakeDamage(raw, impactInfo.Source, ShipDamageModel.IsCritical(profile, raw), impactInfo.Point, impactInfo.Normal,
                impactInfo.Instigator);
        }

        private void TakeDamage(float rawDamage, ImpactSource source, bool critical, Vector2 point, Vector2 direction,
            GameObject instigator)
        {
            if (IsDead || rawDamage <= 0f || Time.time < invulnerableUntil)
                return;

            // Teammates' weapons pass harmlessly unless friendly fire is on; rams and walls always hurt.
            if (ShipDamageModel.IsWeapon(source) && FriendlyFire.Blocks(gameObject, instigator))
                return;

            // The crash grace window stops one crash counting several times; weapon hits always land.
            if (!ShipDamageModel.IsWeapon(source))
            {
                if (Time.time < crashGraceUntil)
                    return;
                crashGraceUntil = Time.time + profile.hitInvulnerability;
            }

            lastDamageTime = Time.time;
            if (!critical && ShipDamageModel.HitsShield(source))
            {
                float absorbed = Shield.Absorb(rawDamage, Time.time, out bool broke);
                if (absorbed > 0f)
                {
                    ShieldDamaged?.Invoke(new ShipDamage(absorbed, source, point, direction, false, false, Max, instigator,
                        shielded: true));
                }
                if (broke)
                    ShieldBroken?.Invoke();

                rawDamage -= absorbed;
                if (rawDamage <= 0f)
                    return;
            }

            float damage = critical ? Current : ShipDamageModel.Resist(profile, rawDamage);
            Current = Mathf.Max(0f, Current - damage);
            IsDead = Current <= 0f;
            Damaged?.Invoke(new ShipDamage(damage, source, point, direction, critical, IsDead, Max, instigator));

            if (!IsDead)
                return;
            Exploded?.Invoke(critical);
        }
    }

    public readonly struct HealthChanged
    {
        public readonly float PrevHealth;
        public readonly float CurrentHealth;
        public readonly float MaxHealth;
        public readonly float CurrentHealth01 => CurrentHealth / MaxHealth;

        public HealthChanged(float prevHealth, float currentHealth, float maxHealth)
        {
            PrevHealth = prevHealth;
            CurrentHealth = currentHealth;
            MaxHealth = maxHealth;
        }
    }
}
