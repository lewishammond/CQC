using System;
using System.Collections.Generic;
using CQC.Game.PowerUps.Presentation;
using CQC.Game.Props;
using UnityEngine;

namespace CQC.Game.PowerUps
{
    /// <summary>Whether a spawner can be collected right now.</summary>
    public enum PowerUpSpawnerState
    {
        Ready,
        Recharging,
    }

    /// <summary>
    /// A level prop that hands its one <see cref="PowerUpEffect"/> to the first ship (player or bot) that flies within the
    /// touch radius, then recharges for the prop's <c>Cooldown</c> seconds (the respawn time) before it can be collected
    /// again. Set the effect and respawn time per placed copy in the Inspector.
    /// <para>
    /// The look is not handled here: an <see cref="IPowerUpSpawnerView"/> in the prefab's children is told what to show.
    /// Without one the spawner still works, just invisibly.
    /// </para>
    /// </summary>
    [AddComponentMenu("CQC/Level/Power-Up Spawner")]
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public sealed partial class PowerUpSpawner : PropScript
    {
        private static readonly List<PowerUpSpawner> s_All = new();

        /// <summary>Every enabled spawner (ready or not), for bots. Index with a for loop; don't keep it.</summary>
        public static IReadOnlyList<PowerUpSpawner> All => s_All;

        [Tooltip("The effect this spawner gives. One per spawner.")]
        [SerializeField] private PowerUpEffect effect;
        [Tooltip("Shared respawn time and start rules. When set, it overrides the fields below and the Cooldown.")]
        [SerializeField] private PowerUpSpawnerProfile profile;
        [Tooltip("Ready to collect when the match starts. Untick to wait Initial Delay first.")]
        [SerializeField] private bool startReady = true;
        [Tooltip("Seconds before the first pickup when Start Ready is off. 0 waits one full respawn time.")]
        [SerializeField, Min(0f)] private float initialDelay;

        private IPowerUpSpawnerView m_View;
        private float m_RechargeLength;
        private bool m_ShownReady;

        /// <summary>A ship collected the pickup.</summary>
        public event Action<ShipPowerUps> Collected;

        /// <summary>The pickup is available again after recharging.</summary>
        public event Action BecameReady;

        public PowerUpEffect Effect
        {
            get => effect;
            set
            {
                effect = value;
                ConfigureView();
            }
        }

        /// <summary>Seconds from a pickup until it is ready again.</summary>
        public float RespawnSeconds
        {
            get => Cooldown;
            set => Cooldown = value;
        }

        public PowerUpSpawnerState State => IsReady ? PowerUpSpawnerState.Ready : PowerUpSpawnerState.Recharging;

        /// <summary>Respawn progress: 0 just collected, 1 ready.</summary>
        public float Recharge01 => IsReady || m_RechargeLength <= 0f ? 1f : Mathf.Clamp01(1f - ReadyIn / m_RechargeLength);

        protected override void Awake()
        {
            base.Awake();
            m_View = GetComponentInChildren<IPowerUpSpawnerView>(true);
            if (profile != null)
            {
                Cooldown = profile.respawnSeconds;
                startReady = profile.startReady;
                initialDelay = profile.initialDelay;
            }
        }

        public PowerUpSpawnerProfile Profile => profile;

        private void OnEnable()
        {
            if (!s_All.Contains(this))
                s_All.Add(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            s_All.Remove(this);
        }

        private void Start()
        {
            ConfigureView();
            if (!startReady)
            {
                m_RechargeLength = initialDelay > 0f ? initialDelay : Cooldown;
                StartCooldown(m_RechargeLength);
            }

            m_ShownReady = IsReady;
            if (m_ShownReady)
                m_View?.ShowReady(true);
            else
                m_View?.SetRecharge01(Recharge01);
        }

        private void Update()
        {
            if (m_ShownReady)
                return;

            if (!IsReady)
            {
                m_View?.SetRecharge01(Recharge01);
                return;
            }

            m_ShownReady = true;
            m_View?.SetRecharge01(1f);
            m_View?.ShowReady(false);
            BecameReady?.Invoke();
        }

        protected override void OnTouchStart(Transform other)
        {
            if (effect == null || !IsReady)
                return;

            var ship = other.GetComponentInParent<ShipPowerUps>();
            if (ship == null || !ship.TryApply(effect) || !TryUse())
                return;

            m_RechargeLength = Cooldown;
            m_ShownReady = false;
            m_View?.PlayCollected(other.position);
            m_View?.SetRecharge01(0f);
            Collected?.Invoke(ship);
        }

        private void ConfigureView()
        {
            if (m_View != null && effect != null)
                m_View.Configure(effect.Icon, effect.Color);
        }
    }
}
