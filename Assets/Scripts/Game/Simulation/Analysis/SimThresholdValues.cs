using System;

namespace CQC.Game.Simulation.Analysis
{
    /// <summary>
    /// Limits the red-flag detector and the report's "healthy" bands use. Distances are fractions of the arena radius so
    /// they work on any map. Tuned in the Sim Thresholds asset.
    /// </summary>
    [Serializable]
    public sealed class SimThresholdValues
    {
        // ---- Movement bugs ----
        /// <summary>Seconds of alive samples looked at together when checking for stuck or circling ships.</summary>
        public float MovementWindowSeconds = 10f;
        /// <summary>Stuck: the ship stayed within this fraction of the arena radius for a whole window.</summary>
        public float StuckRadiusFraction = 0.03f;
        /// <summary>Circling: positions in a window spread less than this fraction of the arena radius...</summary>
        public float CirclingRadiusFraction = 0.12f;
        /// <summary>...while the path covered at least this many loops of that spread...</summary>
        public float CirclingMinLoops = 2f;
        /// <summary>...and the ship neither dealt nor took damage.</summary>
        public bool CirclingIgnoresFights = true;

        // ---- AI decisions ----
        /// <summary>Thrashing: more decision changes than this in one brain within 2 seconds.</summary>
        public int ThrashChangesPer2Seconds = 8;
        /// <summary>Comma-separated parts of brain names to skip when checking for thrashing (the shoot brain pulses
        /// Fire/Hold with every shot, which is normal).</summary>
        public string ThrashIgnoredBrains = "Shoot";
        /// <summary>Locked: the same Move decision for longer than this (seconds) while enemies are alive.</summary>
        public float LockedDecisionSeconds = 90f;
        /// <summary>A ship alive for this long that never fired.</summary>
        public float NeverFiresAfterSeconds = 60f;

        // ---- Match ----
        /// <summary>Ended on the clock with the top score below this fraction of the score limit: the match dragged.</summary>
        public float DraggedScoreFraction = 0.3f;
        /// <summary>One continuous out-of-bounds spell longer than this (seconds).</summary>
        public float LongOutOfBoundsSeconds = 8f;
        /// <summary>Positions further out than this multiple of the arena radius are treated as broken.</summary>
        public float BadPositionRadiusMultiple = 3f;
        /// <summary>A single frame slower than this (milliseconds, real time).</summary>
        public float FrameSpikeMs = 150f;
        /// <summary>Death within this many seconds of respawning counts as a spawn kill.</summary>
        public float SpawnKillSeconds = 3f;
        /// <summary>Spawn kills above this share of all deaths get flagged.</summary>
        public float SpawnKillShare = 0.15f;
        /// <summary>No fight (damage) for longer than this many seconds after GO.</summary>
        public float FirstFightSeconds = 30f;

        // ---- Heatmaps ----
        /// <summary>Heatmap cells across the arena's diameter.</summary>
        public int HeatmapCells = 32;
        /// <summary>Damage within this many seconds counts the ship as "in a fight" (pacing, downtime).</summary>
        public float FightWindowSeconds = 4f;
    }
}
