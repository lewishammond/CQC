using System;
using System.Collections.Generic;
using System.Threading;
using CQC.Game.GameModes;
using CQC.Game.MatchSpawning;
using CQC.Game.Ship;
using CQC.Game.ShipSpawner;
using Game.Player;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.Match
{
    /// <summary>Respawn timing that belongs to the match, not to a mode's choice of when and where.</summary>
    [Serializable]
    public sealed class ShipRespawnSettings
    {
        [Min(0f), Tooltip("Seconds a respawned ship ignores all damage.")]
        public float protectionSeconds = 1.5f;

        [Min(0f), Tooltip("Seconds before the respawn that the arrival point lights up. Shortened when the wait is shorter.")]
        public float telegraphLead = 0.6f;

        [Min(0f), Tooltip("Seconds after a death to watch the explosion and damage numbers before the respawn sequence " +
                          "(death screen and countdown) starts. Not used for instant respawns. The ship has no controls.")]
        public float observeSeconds = 1.25f;
    }

    /// <summary>
    /// Brings dead ships back for one match. Asks the mode's <see cref="IMatchRespawnBehaviour"/> whether and when each
    /// ship returns, tells <see cref="MatchContext"/> (so HUDs can show a death screen), then picks the spot, warns of it
    /// and revives the ship. Covers players and bots alike; disposing it cancels every pending respawn.
    /// </summary>
    public sealed class ShipRespawnController : IDisposable
    {
        private readonly MatchContext m_Match;
        private readonly IMatchRespawnBehaviour m_Behaviour;
        private readonly ShipRespawnSettings m_Settings;
        private readonly HashSet<ShipLifecycle> m_Watched = new();
        private readonly List<ShipSpawner.ShipSpawner> m_Spawners = new();
        private readonly CancellationTokenSource m_Cancel = new();
        // Points picked for ships still telegraphing their respawn, so two ships never come back on one spawner.
        private readonly List<Vector2> m_Reserved = new();

        public ShipRespawnController(MatchContext match, IMatchRespawnBehaviour behaviour, ShipRespawnSettings settings)
        {
            m_Match = match ?? throw new ArgumentNullException(nameof(match));
            m_Behaviour = behaviour ?? throw new ArgumentNullException(nameof(behaviour));
            m_Settings = settings ?? new ShipRespawnSettings();
            m_Spawners.AddRange(Object.FindObjectsByType<ShipSpawner.ShipSpawner>());

            var ships = ShipRegistry.All;
            for (int i = 0; i < ships.Count; i++)
                Watch(ships[i]);
            ShipRegistry.Registered += Watch;
        }

        public void Dispose()
        {
            ShipRegistry.Registered -= Watch;
            foreach (var lifecycle in m_Watched)
            {
                if (lifecycle != null)
                    lifecycle.Died -= OnDied;
            }
            m_Watched.Clear();

            m_Cancel.Cancel();
            m_Cancel.Dispose();
        }

        // Dead ships leave the registry, so stay subscribed until the match ends rather than unwatching them.
        private void Watch(ShipMovement ship)
        {
            if (ship == null)
                return;

            var lifecycle = ship.GetComponentInParent<ShipLifecycle>();
            if (lifecycle == null)
                lifecycle = ship.GetComponentInChildren<ShipLifecycle>(true);
            if (lifecycle != null && m_Watched.Add(lifecycle))
                lifecycle.Died += OnDied;
        }

        private void OnDied(ShipLifecycle lifecycle, ShipDamage fatalHit)
        {
            int victimId = ShipOwner.IdOf(lifecycle.gameObject);
            int killerId = fatalHit.Instigator != null ? ShipOwner.IdOf(fatalHit.Instigator) : PlayerKilledEvent.NoKiller;
            IPlayer victim = FindPlayer(victimId);

            RespawnPlan plan = m_Behaviour.Plan(BuildRequest(lifecycle, victimId, victim, killerId));
            float delay = plan.WillRespawn ? plan.DelaySeconds : 0f;
            bool instant = plan.WillRespawn && delay <= 0f;
            float observe = instant ? 0f : m_Settings.observeSeconds;
            _ = RespawnAsync(lifecycle, victimId, victim, killerId, plan.WillRespawn, observe, delay, m_Cancel.Token);
        }

        private async Awaitable RespawnAsync(ShipLifecycle lifecycle, int victimId, IPlayer victim, int killerId,
            bool willRespawn, float observe, float delay, CancellationToken token)
        {
            try
            {
                // Let the player watch their ship go before the death screen and countdown start.
                if (observe > 0f)
                {
                    await Awaitable.WaitForSecondsAsync(observe, token);
                    if (lifecycle == null || lifecycle.IsAlive)
                        return;
                }

                m_Match.RaiseShipDeathResolved(
                    new ShipDeathResolvedEvent(victimId, killerId, willRespawn, delay, Time.time + delay));
                if (!willRespawn)
                    return;

                float lead = Mathf.Min(m_Settings.telegraphLead, delay);
                if (delay - lead > 0f)
                    await Awaitable.WaitForSecondsAsync(delay - lead, token);
                if (lifecycle == null || lifecycle.IsAlive)
                    return;

                RespawnPoint point = PickPoint(lifecycle, victimId, victim, killerId);
                m_Reserved.Add(point.Position);
                try
                {
                    lifecycle.TelegraphRespawn(point.Position, point.HeadingDegrees, lead);
                    if (lead > 0f)
                        await Awaitable.WaitForSecondsAsync(lead, token);
                    if (lifecycle == null || lifecycle.IsAlive)
                        return;

                    lifecycle.Respawn(point.Position, point.HeadingDegrees, m_Settings.protectionSeconds);
                }
                finally
                {
                    // Once respawned the ship is in ShipRegistry and blocks the spawner itself.
                    m_Reserved.Remove(point.Position);
                }

                m_Match.RaiseShipRespawned(victimId);
            }
            catch (OperationCanceledException)
            {
                // The match ended first.
            }
        }

        private RespawnPoint PickPoint(ShipLifecycle lifecycle, int victimId, IPlayer victim, int killerId)
        {
            if (m_Behaviour.TrySelectPoint(BuildRequest(lifecycle, victimId, victim, killerId), out RespawnPoint point))
                return point;

            // Nowhere suited the mode: back to the ship's own starting spawner, or where it died.
            foreach (var spawner in m_Spawners)
            {
                if (spawner is IStartingSpawner starting && starting.StartingId == victimId)
                    return RespawnPoint.At(spawner);
            }

            Transform ship = lifecycle.transform;
            return new RespawnPoint(ship.position, ship.eulerAngles.z);
        }

        private RespawnRequest BuildRequest(ShipLifecycle lifecycle, int victimId, IPlayer victim, int killerId)
            => new(victimId, victim, lifecycle.gameObject, killerId, ShipRegistry.All, m_Spawners, m_Reserved);

        private static IPlayer FindPlayer(int shipId)
        {
            if (shipId == ShipOwner.NoOwner || shipId >= ShipOwner.FirstNonPlayerId)
                return null;
            return IPlayerDatabase.Get().TryGetPlayer(shipId, out IPlayer player) ? player : null;
        }
    }
}
