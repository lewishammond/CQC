using CQC.Game.Teams;

namespace CQC.Game.GameModes
{
    /// <summary>A ship brought the other team's flag home to its own base and scored.</summary>
    public readonly struct FlagCapturedEvent
    {
        /// <summary>The ship that carried the flag in.</summary>
        public readonly int ShipId;
        /// <summary>The team that scores.</summary>
        public readonly TeamId ScoringTeam;
        /// <summary>The team whose flag was captured.</summary>
        public readonly TeamId FlagTeam;

        public FlagCapturedEvent(int shipId, TeamId scoringTeam, TeamId flagTeam)
        {
            ShipId = shipId;
            ScoringTeam = scoringTeam;
            FlagTeam = flagTeam;
        }
    }
}
