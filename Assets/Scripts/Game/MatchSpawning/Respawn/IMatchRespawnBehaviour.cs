using System.Collections.Generic;
using CQC.Game.Ship;
using Game.Player;
using UnityEngine;

namespace CQC.Game.MatchSpawning
{
    /// <summary>
    /// How a game mode brings dead ships back: whether a ship respawns at all (a one-life mode says
    /// <see cref="RespawnPlan.Never"/>), how long it waits, and where it comes back. A mode supplies one through
    /// <c>AbstractGameModeImplementation.CreateRespawnBehaviour</c>.
    /// </summary>
    public interface IMatchRespawnBehaviour
    {
        /// <summary>Called the moment a ship dies: does it come back, and after how long?</summary>
        RespawnPlan Plan(in RespawnRequest request);

        /// <summary>
        /// Called when the wait is over (everyone has moved since the death): where does the ship come back? False when
        /// nowhere fits; the ship then returns to its starting spawner.
        /// </summary>
        bool TrySelectPoint(in RespawnRequest request, out RespawnPoint point);
    }

    /// <summary>A ship that died and what the arena looks like right now.</summary>
    public readonly struct RespawnRequest
    {
        /// <summary>The dead ship's id (<see cref="ShipOwner"/>): a player id, or a bot's id.</summary>
        public readonly int VictimId;
        /// <summary>The player flying the dead ship; null for bots.</summary>
        public readonly IPlayer Victim;
        public readonly GameObject Ship;
        /// <summary>Who scored the kill; <see cref="ShipOwner.NoOwner"/> for walls and other accidents.</summary>
        public readonly int KillerId;
        /// <summary>Every ship flying right now. The dead ship is not among them.</summary>
        public readonly IReadOnlyList<ShipMovement> LiveShips;
        /// <summary>Every spawner in the level.</summary>
        public readonly IReadOnlyList<ShipSpawner.ShipSpawner> Spawners;
        /// <summary>
        /// Points other dead ships are about to respawn at. Those ships aren't flying yet, so they're missing from
        /// <see cref="LiveShips"/>; treat these as occupied. May be null.
        /// </summary>
        public readonly IReadOnlyList<Vector2> ReservedPoints;

        public RespawnRequest(int victimId, IPlayer victim, GameObject ship, int killerId,
            IReadOnlyList<ShipMovement> liveShips, IReadOnlyList<ShipSpawner.ShipSpawner> spawners,
            IReadOnlyList<Vector2> reservedPoints = null)
        {
            ReservedPoints = reservedPoints;
            VictimId = victimId;
            Victim = victim;
            Ship = ship;
            KillerId = killerId;
            LiveShips = liveShips;
            Spawners = spawners;
        }
    }

    /// <summary>Whether a dead ship comes back, and after how many seconds.</summary>
    public readonly struct RespawnPlan
    {
        public readonly bool WillRespawn;
        public readonly float DelaySeconds;

        private RespawnPlan(bool willRespawn, float delaySeconds)
        {
            WillRespawn = willRespawn;
            DelaySeconds = delaySeconds;
        }

        /// <summary>Out for the rest of the match.</summary>
        public static RespawnPlan Never => new(false, 0f);

        /// <summary>Back after <paramref name="seconds"/>; 0 is instant.</summary>
        public static RespawnPlan After(float seconds) => new(true, Mathf.Max(0f, seconds));
    }

    /// <summary>Where a ship respawns and which way its nose points.</summary>
    public readonly struct RespawnPoint
    {
        public readonly Vector2 Position;
        public readonly float HeadingDegrees;

        public RespawnPoint(Vector2 position, float headingDegrees)
        {
            Position = position;
            HeadingDegrees = headingDegrees;
        }

        public static RespawnPoint At(ShipSpawner.ShipSpawner spawner) => new(spawner.Position, spawner.HeadingDegrees);
    }
}
