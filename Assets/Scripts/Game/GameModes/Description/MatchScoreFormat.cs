namespace CQC.Game.GameModes
{
    /// <summary>What a mode's score measures, which decides how results rank it and show it.</summary>
    public enum MatchScoreFormat
    {
        /// <summary>Ships shot down. Most wins.</summary>
        Kills,
        /// <summary>Flags brought home. Most wins.</summary>
        Captures,
        /// <summary>Seconds spent holding the zone. Most wins.</summary>
        ZoneTime,
        /// <summary>Loot held at the end. Most wins.</summary>
        Loot,
        /// <summary>Seconds to finish the course. Fastest wins; pilots who didn't finish come last.</summary>
        FinishTime,
        /// <summary>Metres flown along the course. Furthest wins.</summary>
        Distance,
        /// <summary>Lives left. Most wins; pilots who ran out rank by how long they survived.</summary>
        Lives,
    }
}
