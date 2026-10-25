using System;
using System.Collections.Generic;
using CQC.Game.Lifecycle;
using CQC.Game.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Where and when a dead ship is about to come back.</summary>
    public readonly struct RespawnTelegraph
    {
        public readonly Vector2 Position;
        public readonly float HeadingDegrees;
        /// <summary>Seconds until the ship appears.</summary>
        public readonly float Lead;

        public RespawnTelegraph(Vector2 position, float headingDegrees, float lead)
        {
            Position = position;
            HeadingDegrees = headingDegrees;
            Lead = lead;
        }
    }

    /// <summary>
    /// Kills and revives a ship in place. When its health runs out the ship stops flying, firing and taking hits, and
    /// every <see cref="IRespawnable"/> below it is told; <see cref="Respawn"/> brings the same object back somewhere
    /// else as good as new. Knows nothing about matches: whoever runs the match decides when and where to respawn.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)] // Wakes before the effects that read its parts.
    public sealed partial class ShipLifecycle : MonoBehaviour
    {
        [SerializeField] private ShipHealth health;
        [SerializeField] private ShipActivation activation;
        [SerializeField] private ShipMovement movement;

        [SerializeField, Tooltip("Switched off while dead so the wreck takes no more hits. Empty = the ship's ImpactReceivers.")]
        private Behaviour[] offWhileDead;

        [SerializeField, Min(0f), Tooltip("Seconds after death before the hull disappears; death effects time their final burst to this.")]
        private float hideHullAfter = 0.45f;

        private readonly List<IRespawnable> m_Respawnables = new();
        private int m_Deaths;

        public bool IsAlive { get; private set; } = true;
        public ShipHealth Health => health;
        public ShipActivation Activation => activation;
        /// <summary>Seconds from death until the hull is hidden.</summary>
        public float HideHullAfter => hideHullAfter;

        /// <summary>Raised once per death, after the ship has stopped, with the hit that killed it.</summary>
        public event Action<ShipLifecycle, ShipDamage> Died;

        /// <summary>Raised shortly before a respawn, so effects can warn of where the ship will appear.</summary>
        public event Action<ShipLifecycle, RespawnTelegraph> RespawnTelegraphed;

        /// <summary>Raised after the ship is back, reset and in place.</summary>
        public event Action<ShipLifecycle> Respawned;

        private void Awake()
        {
            if (health == null)
                health = GetComponentInChildren<ShipHealth>(true);
            if (activation == null)
                activation = GetComponentInChildren<ShipActivation>(true);
            if (movement == null)
                movement = GetComponentInChildren<ShipMovement>(true);
            if (offWhileDead == null || offWhileDead.Length == 0)
                offWhileDead = GetComponentsInChildren<ImpactReceiver>(true);
        }

        private void OnEnable()
        {
            if (health != null)
                health.Damaged += OnDamaged;
            RegisterDebugMenu();
        }

        private void OnDisable()
        {
            if (health != null)
                health.Damaged -= OnDamaged;
            UnregisterDebugMenu();
        }

        partial void RegisterDebugMenu();
        partial void UnregisterDebugMenu();

        private void OnDamaged(ShipDamage damage)
        {
            if (damage.Fatal)
                Die(damage);
        }

        private void Die(ShipDamage fatalHit)
        {
            if (!IsAlive)
                return;

            IsAlive = false;
            m_Deaths++;
            if (activation != null)
                activation.ActivateControls(false);
            SetEnabled(offWhileDead, false);

            GetComponentsInChildren(true, m_Respawnables);
            foreach (var respawnable in m_Respawnables)
                respawnable.OnDied();

            _ = HideHullAsync(m_Deaths);
            Died?.Invoke(this, fatalHit);
        }

        private async Awaitable HideHullAsync(int death)
        {
            try
            {
                if (hideHullAfter > 0f)
                    await Awaitable.WaitForSecondsAsync(hideHullAfter, destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            // A quick respawn may already have brought the ship back.
            if (!IsAlive && death == m_Deaths && activation != null)
                activation.ActivateVisuals(false);
        }

        /// <summary>Warns that the ship will respawn at <paramref name="position"/> in <paramref name="lead"/> seconds.</summary>
        public void TelegraphRespawn(Vector2 position, float headingDegrees, float lead)
        {
            if (IsAlive)
                return;

            // The hidden wreck moves ahead of time so cameras following it travel to the arrival point.
            if (movement != null)
                movement.Teleport(position, headingDegrees);
            else
                transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, headingDegrees));
            RespawnTelegraphed?.Invoke(this, new RespawnTelegraph(position, headingDegrees, lead));
        }

        /// <summary>
        /// Brings a dead ship back at <paramref name="position"/>, nose along <paramref name="headingDegrees"/>, at
        /// rest, with full health and an undamaged hull, untouchable for <paramref name="protectionSeconds"/>.
        /// </summary>
        public void Respawn(Vector2 position, float headingDegrees, float protectionSeconds)
        {
            if (IsAlive)
                return;

            // Controls first: they switch the physics body back on, which the teleport then moves.
            if (activation != null)
                activation.ActivateControls(true);
            if (movement != null)
                movement.Teleport(position, headingDegrees);
            else
                transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, headingDegrees));
            SetEnabled(offWhileDead, true);

            GetComponentsInChildren(true, m_Respawnables);
            foreach (var respawnable in m_Respawnables)
                respawnable.OnRespawned();

            if (health != null && protectionSeconds > 0f)
                health.GrantInvulnerability(protectionSeconds);
            if (activation != null)
                activation.ActivateVisuals(true);

            IsAlive = true;
            Respawned?.Invoke(this);
        }

        private static void SetEnabled(Behaviour[] behaviours, bool enabled)
        {
            if (behaviours == null)
                return;
            foreach (var behaviour in behaviours)
            {
                if (behaviour != null)
                    behaviour.enabled = enabled;
            }
        }
    }
}
