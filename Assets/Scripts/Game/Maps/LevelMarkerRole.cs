namespace CQC.Game.Maps
{
    /// <summary>
    /// What a level marker is for. Game modes list the roles a level must provide; the level's markers supply them.
    /// Append new roles at the end: the values are saved in scenes and mode assets.
    /// </summary>
    public enum LevelMarkerRole
    {
        /// <summary>An area to hold or contest, e.g. the King of the Hill zone.</summary>
        ObjectiveZone = 0,
        /// <summary>A point a race passes through; markers are ordered by their index.</summary>
        Checkpoint = 1,
        /// <summary>A team's flag stand; the marker's index is the team.</summary>
        FlagBase = 2,
    }
}
