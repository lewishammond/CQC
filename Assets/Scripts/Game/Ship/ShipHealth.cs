using System;
using CQC.Game.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Ship health driven by a <see cref="ShipDamageProfile"/>: wall and ram hits deal speed-based damage, a hard enough
    /// crash explodes the ship outright, and health regenerates after a quiet spell.
    /// </summary>
    public partial class ShipHealth : MonoBehaviour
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

        /// <summary>Deals <paramref name="rawDamage"/> before resistance and source multipliers, e.g. from a weapon.</summary>
        public void ApplyDamage(float rawDamage, ImpactSource source) =>
            ApplyDamage(rawDamage, source, transform.position, Vector2.zero);

        /// <summary>As <see cref="ApplyDamage(float, ImpactSource)"/>, landing at <paramref name="point"/> and pushing along
        /// <paramref name="direction"/> (away from the attacker).</summary>
        public void ApplyDamage(float rawDamage, ImpactSource source, Vector2 point, Vector2 direction)
        {
            if (profile == null)
                return;
            if (source == ImpactSource.Bullet)
                rawDamage *= profile.bulletDamageMultiplier;
            TakeDamage(rawDamage, source, critical: false, point, direction);
        }

        private void OnImpact(ImpactInfo impactInfo)
        {
            // Bullets carry no damage stat yet; weapons call ApplyDamage directly once they do.
            if (profile == null || impactInfo.Source == ImpactSource.Bullet)
                return;

            float raw = ShipDamageModel.ImpactDamage(profile, impactInfo.Speed, impactInfo.Source);
            TakeDamage(raw, impactInfo.Source, ShipDamageModel.IsCritical(profile, raw), impactInfo.Point, impactInfo.Normal);
        }

        private void TakeDamage(float rawDamage, ImpactSource source, bool critical, Vector2 point, Vector2 direction)
        {
            if (IsDead || rawDamage <= 0f || Time.time < invulnerableUntil)
                return;

            float damage = critical ? Current : ShipDamageModel.Resist(profile, rawDamage);
            Current = Mathf.Max(0f, Current - damage);
            lastDamageTime = Time.time;
            invulnerableUntil = Time.time + profile.hitInvulnerability;
            IsDead = Current <= 0f;
            Damaged?.Invoke(new ShipDamage(damage, source, point, direction, critical, IsDead, Max));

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
