using System;
using System.Collections.Generic;
using CQC.Game.Background;
using CQC.Game.GameModes;
using CQC.Game.Physics;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.Arena
{
    /// <summary>
    /// Runs the arena's rule during play: a ship outside <see cref="ArenaBounds"/> starts a self-destruct countdown
    /// (announced through <see cref="MatchContext.ShipOutOfBoundsChanged"/>) and is destroyed when it runs out, which
    /// counts as a death with no killer. Also feeds ship positions to the sky so the edge brightens near them.
    /// </summary>
    [RequireComponent(typeof(ArenaBounds))]
    public sealed class ArenaBoundsEnforcer : MonoBehaviour
    {
        private readonly Dictionary<ShipMovement, ShipHealth> m_Health = new();
        private readonly Vector2[] m_ShipPositions = new Vector2[SpaceBackground.MaxArenaShips];
        private ArenaBounds m_Bounds;
        private OutOfBoundsTracker m_Tracker;

        private void Awake()
        {
            m_Bounds = GetComponent<ArenaBounds>();
            m_Tracker = new OutOfBoundsTracker(m_Bounds.SelfDestructSeconds);
        }

        private void OnEnable()
        {
            ShipRegistry.Unregistered += OnShipUnregistered;
        }

        private void OnDisable()
        {
            ShipRegistry.Unregistered -= OnShipUnregistered;
            m_Tracker.Clear();
            m_Health.Clear();
        }

        private void FixedUpdate()
        {
            m_Tracker.CountdownSeconds = m_Bounds.SelfDestructSeconds;
            float now = Time.time;
            var ships = ShipRegistry.All;
            for (int i = 0; i < ships.Count; i++)
            {
                ShipMovement ship = ships[i];
                ShipHealth health = HealthOf(ship);
                int shipId = ShipOwner.IdOf(ship.gameObject);
                if (health == null || health.IsDead)
                {
                    if (m_Tracker.Forget(shipId))
                        Raise(shipId, false, 0f);
                    continue;
                }

                bool inside = m_Bounds.Contains(ship.Position);
                switch (m_Tracker.Tick(shipId, inside, now, out float deadline))
                {
                    case OutOfBoundsChange.Left:
                        Raise(shipId, true, deadline);
                        break;
                    case OutOfBoundsChange.Returned:
                        Raise(shipId, false, 0f);
                        break;
                    case OutOfBoundsChange.Expired:
                        Raise(shipId, false, 0f);
                        health.Kill(ImpactSource.OutOfBounds);
                        break;
                }
            }
        }

        // Presentation only: the sky's edge brightens near ships.
        private void LateUpdate()
        {
            SpaceBackground background = m_Bounds.Background;
            if (background == null)
                return;

            var ships = ShipRegistry.All;
            int count = Mathf.Min(ships.Count, m_ShipPositions.Length);
            for (int i = 0; i < count; i++)
                m_ShipPositions[i] = ships[i].Position;
            background.SetArenaShips(new ReadOnlySpan<Vector2>(m_ShipPositions, 0, count));
        }

        private ShipHealth HealthOf(ShipMovement ship)
        {
            if (!m_Health.TryGetValue(ship, out ShipHealth health))
            {
                health = ship.GetComponentInParent<ShipHealth>();
                if (health == null)
                    health = ship.GetComponentInChildren<ShipHealth>();
                m_Health[ship] = health;
            }
            return health;
        }

        private void OnShipUnregistered(ShipMovement ship)
        {
            m_Health.Remove(ship);
            int shipId = ShipOwner.IdOf(ship.gameObject);
            if (m_Tracker.Forget(shipId))
                Raise(shipId, false, 0f);
        }

        private static void Raise(int shipId, bool outside, float deadline)
        {
            if (MatchContext.TryGetInstance(out var context))
                context.RaiseShipOutOfBounds(new ShipOutOfBoundsEvent(shipId, outside, deadline));
        }
    }
}
