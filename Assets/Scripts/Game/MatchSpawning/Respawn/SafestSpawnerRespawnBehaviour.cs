using System;
using CQC.Game.Ship;
using CQC.Game.Teams;
using UnityEngine;

namespace CQC.Game.MatchSpawning
{
    /// <summary>Tuning for <see cref="SafestSpawnerRespawnBehaviour"/>: how much each kind of threat counts.</summary>
    [Serializable]
    public sealed class SafestSpawnerSettings
    {
        [Min(0.1f), Tooltip("An enemy this far away counts half as much as one on top of the spawner, in metres.")]
        public float threatFalloffDistance = 12f;

        [Min(0f), Tooltip("Extra threat from an enemy whose nose points at the spawner. 1 = pointing straight at it doubles its threat.")]
        public float facingWeight = 1.5f;

        [Min(1f), Tooltip("How much more the ship that made the kill counts than other enemies.")]
        public float killerWeight = 2f;

        [Min(0f), Tooltip("Spawners with any ship closer than this are skipped, in metres.")]
        public float clearance = 2f;
    }

    /// <summary>
    /// The default: every ship comes back after the mode's respawn time, at the spawner where it is least likely to be
    /// killed. Each spawner is scored by the enemies flying right now: near ones count most, ones pointing at it count
    /// more, the killer counts extra. Spawners with a ship on top of them are skipped.
    /// </summary>
    public sealed class SafestSpawnerRespawnBehaviour : IMatchRespawnBehaviour
    {
        private const float Tie = 1e-4f;

        private readonly Func<float> m_DelaySeconds;
        private readonly SafestSpawnerSettings m_Settings;

        /// <param name="delaySeconds">Read at each death, so rule changes apply straight away.</param>
        /// <param name="settings">Threat weights; null uses the defaults.</param>
        public SafestSpawnerRespawnBehaviour(Func<float> delaySeconds, SafestSpawnerSettings settings = null)
        {
            m_DelaySeconds = delaySeconds ?? throw new ArgumentNullException(nameof(delaySeconds));
            m_Settings = settings ?? new SafestSpawnerSettings();
        }

        public RespawnPlan Plan(in RespawnRequest request) => RespawnPlan.After(m_DelaySeconds());

        public bool TrySelectPoint(in RespawnRequest request, out RespawnPoint point)
        {
            point = default;
            if (request.Spawners == null)
                return false;

            // Team modes: the ship's own base and shared spawners first; another team's base only if there is no other.
            TeamId team = ShipTeam.Of(request.Ship);
            if (team != TeamId.None &&
                (TryPickSafest(request, true, team, out point) || TryPickSafest(request, false, team, out point)))
            {
                TeamsDebug.Trace($"{TeamsDebug.Describe(request.Ship)} respawns at a team {team} or shared spawner.", request.Ship);
                return true;
            }

            if (team != TeamId.None)
                TeamsDebug.Warn($"{TeamsDebug.Describe(request.Ship)} found no team {team} or shared spawner; " +
                                "respawning at any spawner, possibly the enemy base.", request.Ship);

            // Clear spawners first; if every one is crowded, the least dangerous crowded one still beats nothing.
            return TryPickSafest(request, requireClearance: true, TeamId.None, out point) ||
                   TryPickSafest(request, requireClearance: false, TeamId.None, out point);
        }

        /// <summary>How likely a ship appearing at <paramref name="position"/> is to be shot right now; 0 = no enemies.</summary>
        public float Danger(in RespawnRequest request, Vector2 position)
            => Danger(request, position, FindShip(request, request.KillerId));

        /// <param name="team">Only spawners this team may use; <see cref="TeamId.None"/> allows every spawner.</param>
        private bool TryPickSafest(in RespawnRequest request, bool requireClearance, TeamId team, out RespawnPoint point)
        {
            point = default;
            ShipMovement killer = FindShip(request, request.KillerId);
            float bestDanger = float.PositiveInfinity;
            float bestKillerDistance = float.NegativeInfinity;
            bool found = false;

            for (int i = 0; i < request.Spawners.Count; i++)
            {
                var spawner = request.Spawners[i];
                if (spawner == null || (team != TeamId.None && !spawner.AllowsTeam(team)))
                    continue;

                Vector2 position = spawner.Position;
                if (requireClearance && IsCrowded(request, position))
                    continue;

                float danger = Danger(request, position, killer);
                float killerDistance = killer != null ? Vector2.Distance(killer.transform.position, position) : 0f;
                bool safer = danger < bestDanger - Tie;
                bool asSafeButFurther = Mathf.Abs(danger - bestDanger) <= Tie && killerDistance > bestKillerDistance;
                if (!safer && !asSafeButFurther)
                    continue;

                bestDanger = danger;
                bestKillerDistance = killerDistance;
                point = RespawnPoint.At(spawner);
                found = true;
            }

            return found;
        }

        private float Danger(in RespawnRequest request, Vector2 position, ShipMovement killer)
        {
            float danger = 0f;
            var ships = request.LiveShips;
            if (ships == null)
                return danger;

            for (int i = 0; i < ships.Count; i++)
            {
                var ship = ships[i];
                // Teammates are no threat.
                if (ship == null || IsVictim(request, ship) || ShipTeam.AreTeammates(ship.gameObject, request.Ship))
                    continue;

                Vector2 toSpawn = position - (Vector2)ship.transform.position;
                float distance = toSpawn.magnitude;
                float ratio = distance / m_Settings.threatFalloffDistance;
                float threat = 1f / (1f + ratio * ratio);

                // Noses point along transform.up.
                float facing = distance > Tie ? Mathf.Max(0f, Vector2.Dot(ship.transform.up, toSpawn / distance)) : 1f;
                threat *= 1f + m_Settings.facingWeight * facing;

                if (ship == killer)
                    threat *= m_Settings.killerWeight;
                danger += threat;
            }

            return danger;
        }

        private bool IsCrowded(in RespawnRequest request, Vector2 position)
        {
            float clearanceSqr = m_Settings.clearance * m_Settings.clearance;
            var reserved = request.ReservedPoints;
            if (reserved != null)
            {
                for (int i = 0; i < reserved.Count; i++)
                {
                    if ((reserved[i] - position).sqrMagnitude < clearanceSqr)
                        return true;
                }
            }

            var ships = request.LiveShips;
            if (ships == null)
                return false;

            for (int i = 0; i < ships.Count; i++)
            {
                var ship = ships[i];
                if (ship != null && !IsVictim(request, ship) &&
                    ((Vector2)ship.transform.position - position).sqrMagnitude < clearanceSqr)
                    return true;
            }

            return false;
        }

        private static bool IsVictim(in RespawnRequest request, ShipMovement ship) =>
            request.Ship != null && ship.transform.IsChildOf(request.Ship.transform);

        private static ShipMovement FindShip(in RespawnRequest request, int shipId)
        {
            if (shipId == ShipOwner.NoOwner || request.LiveShips == null)
                return null;

            for (int i = 0; i < request.LiveShips.Count; i++)
            {
                var ship = request.LiveShips[i];
                if (ship != null && ShipOwner.IdOf(ship.gameObject) == shipId)
                    return ship;
            }

            return null;
        }
    }
}
