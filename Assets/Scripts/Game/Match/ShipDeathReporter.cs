using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Ship;
using CQC.Game.UI.Palette;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Match
{
    /// <summary>
    /// Reports every ship's death to <see cref="MatchContext"/>, whoever flies it. Watches each ship that enables while
    /// it is alive, so ships spawned mid-match (respawns, bots) are covered without extra wiring.
    /// </summary>
    public sealed class ShipDeathReporter : IDisposable
    {
        // Player ids are small; other ships count up from here so they never collide with a player.
        private const int FirstNonPlayerId = 100;

        private readonly MatchContext m_Match;
        private readonly Dictionary<ShipMovement, Watch> m_Watches = new();
        private int m_NextShipId = FirstNonPlayerId;

        public ShipDeathReporter(MatchContext match)
        {
            m_Match = match ?? throw new ArgumentNullException(nameof(match));

            var ships = ShipRegistry.All;
            for (int i = 0; i < ships.Count; i++)
                Watch(ships[i]);

            ShipRegistry.Registered += Watch;
            ShipRegistry.Unregistered += Unwatch;
        }

        public void Dispose()
        {
            ShipRegistry.Registered -= Watch;
            ShipRegistry.Unregistered -= Unwatch;

            foreach (var watch in m_Watches.Values)
                watch.Detach();
            m_Watches.Clear();
        }

        private void Watch(ShipMovement ship)
        {
            if (ship == null || m_Watches.ContainsKey(ship))
                return;

            var health = ship.GetComponentInParent<ShipHealth>();
            if (health == null)
                health = ship.GetComponentInChildren<ShipHealth>(true);
            if (health == null)
                return;

            m_Watches.Add(ship, new Watch(this, ship.gameObject, health));
        }

        private void Unwatch(ShipMovement ship)
        {
            if (ship == null || !m_Watches.Remove(ship, out var watch))
                return;
            watch.Detach();
        }

        private void ReportKill(GameObject victim, GameObject instigator)
        {
            int victimId = IdOrAssign(victim);
            int killerId = instigator != null ? IdOrAssign(instigator) : PlayerKilledEvent.NoKiller;
            m_Match.RaiseShipKilled(victimId, killerId);
        }

        private int IdOrAssign(GameObject ship)
        {
            int id = ShipOwner.IdOf(ship);
            if (id == ShipOwner.NoOwner)
            {
                id = m_NextShipId++;
                ShipOwner.Assign(ship, id);
            }

            EnsureScoreable(id);
            return id;
        }

        // Players score as themselves. Any other ship gets a generic bot entry unless its spawner registered a named one.
        private void EnsureScoreable(int shipId)
        {
            if (m_Match.HasScoreable(shipId))
                return;

            if (IPlayerDatabase.Get().TryGetPlayer(shipId, out IPlayer player))
                m_Match.RegisterScoreable(shipId, player);
            else
                m_Match.RegisterScoreable(shipId,
                    new BotScoreable($"Bot {shipId - FirstNonPlayerId + 1}", Superficial35Palette.Cyan));
        }

        private sealed class Watch
        {
            private readonly ShipDeathReporter m_Reporter;
            private readonly GameObject m_Ship;
            private readonly ShipHealth m_Health;

            public Watch(ShipDeathReporter reporter, GameObject ship, ShipHealth health)
            {
                m_Reporter = reporter;
                m_Ship = ship;
                m_Health = health;
                m_Health.Damaged += OnDamaged;
            }

            public void Detach() => m_Health.Damaged -= OnDamaged;

            private void OnDamaged(ShipDamage damage)
            {
                if (damage.Fatal)
                    m_Reporter.ReportKill(m_Ship, damage.Instigator);
            }
        }
    }
}
