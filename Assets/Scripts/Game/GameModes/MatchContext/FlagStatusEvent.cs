using CQC.Game.Teams;

namespace CQC.Game.GameModes
{
    /// <summary>What just happened to a flag (Capture the Flag). Captures have their own <see cref="FlagCapturedEvent"/>.</summary>
    public enum FlagStatus
    {
        /// <summary>A ship picked the flag up, from its base or off the floor, or stole it from a carrier.</summary>
        Taken,
        /// <summary>The carrier lost the flag (usually by dying); it lies loose with its timer running.</summary>
        Dropped,
        /// <summary>The loose flag went home: a defender touched it, or its timer ran out.</summary>
        Returned,
    }

    /// <summary>A flag was taken, dropped or returned.</summary>
    public readonly struct FlagStatusEvent
    {
        public readonly FlagStatus Status;
        /// <summary>
        /// The ship involved: the taker, the carrier who dropped it, or the defender who returned it. A ship owner id,
        /// or a negative id when no ship was involved (the return timer ran out).
        /// </summary>
        public readonly int ShipId;
        /// <summary>The team whose flag it is.</summary>
        public readonly TeamId FlagTeam;

        public FlagStatusEvent(FlagStatus status, int shipId, TeamId flagTeam)
        {
            Status = status;
            ShipId = shipId;
            FlagTeam = flagTeam;
        }
    }
}
