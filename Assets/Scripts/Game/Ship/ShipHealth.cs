using System;
using CQC.Game.Lifecycle;
using CQC.Game.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Ship health driven by a <see cref="ShipDamageProfile"/>: wall and ram hits deal speed-based damage, a hard enough
    /// crash explodes the ship outright, and health regenerates after a quiet spell.
    /// </summary>
    public partial class ShipHealth : MonoBehaviour, IRespawnable
    {
        [SerializeField] private ShipDamageProfile profile;
        [SerializeField] private ImpactReceiver impactReceiver;

        private float invulnerableUntil;
        private float lastDamageTime;

        public event Action<HealthChanged> HealthChanged;
        
        /// <summary>Raised for every hit that cost health: amount after resistance, where it landed and what caused it.</summary>
        public event Action<ShipDamage> Damaged;

        /// <summary>Raised once when health runs out; <c>true</c> when a single critical hit caused it.</summary>
        public event Action<bool> Exploded;

        public ShipDamageProfile Profile => profile;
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

        /// <summary>Inside the grace window after a hit, when further damage is ignored.</summary>
        public bool IsInvulnerable => Time.time < invulnerableUntil;

        /// <summary>Seconds left in the grace window after a hit; 0 when the ship can be hurt.</summary>
        public float InvulnerableFor => Mathf.Max(0f, invulnerableUntil - Time.time);

        private void Awake()
        {
            ResetHealth();
        }

        private void OnEnable()
        {
            impactReceiver.OnImpact.AddListener(OnImpact);
            RegisterDebugMenu();
        }

        private void OnDisable()
        {
            impactReceiver.OnImpact.RemoveListener(OnImpact);
            UnregisterDebugMenu();
        }

        partial void RegisterDebugMenu();
        partial void UnregisterDebugMenu();

        private void Update()
        {
            if (IsDead || profile == null || profile.regenPerSecond <= 0f || Current >= Max)
                return;
            if (Time.time - lastDamageTime < profile.regenDelay)
                return;

            Current = Mathf.Min(Max, Current + profile.regenPerSecond * Time.deltaTime);
        }

        /// <summary>Back to full health and alive.</summary>
        public void ResetHealth()
        {
            Current = Max;
            IsDead = false;
            invulnerableUntil = 0f;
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

        /// <summary>Health a weapon hit of <paramref name="rawDamage"/> would cost right now: 0 while dead or invulnerable.</summary>
        public float PreviewDamage(float rawDamage, ImpactSource source)
        {
            if (profile == null || IsDead || IsInvulnerable || rawDamage <= 0f)
                return 0f;
            return Mathf.Min(Current, ShipDamageModel.Resist(profile, ShipDamageModel.WeaponDamage(profile, rawDamage, source)));
        }

        private void OnImpact(ImpactInfo impactInfo)
        {
            if (profile == null)
                return;

            // Weapon hits carry their own damage; walls and rams deal damage by impact speed.
            if (impactInfo.Source is ImpactSource.Bullet or ImpactSource.Explosion)
            {
                ApplyDamage(impactInfo.Damage, impactInfo.Source, impactInfo.Point, impactInfo.Normal, impactInfo.Instigator);
                return;
            }

            float raw = ShipDamageModel.ImpactDamage(profile, impactInfo.Speed, impactInfo.Source);
            TakeDamage(raw, impactInfo.Source, ShipDamageModel.IsCritical(profile, raw), impactInfo.Point, impactInfo.Normal,
                impactInfo.Instigator);
        }

        private void TakeDamage(float rawDamage, ImpactSource source, bool critical, Vector2 point, Vector2 direction,
            GameObject instigator)
        {
            if (IsDead || rawDamage <= 0f || Time.time < invulnerableUntil)
                return;

            float damage = critical ? Current : ShipDamageModel.Resist(profile, rawDamage);
            Current = Mathf.Max(0f, Current - damage);
            lastDamageTime = Time.time;
            invulnerableUntil = Time.time + profile.hitInvulnerability;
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
