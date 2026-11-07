using System.Collections.Generic;

namespace CQC.Game.Simulation.Analysis
{
    public static class SimMetricKeys
    {
        public const string Duration = "Duration";
        public const string EndedOnScore = "EndedOnScore";
        public const string KillsPerMinute = "KillsPerMinute";
        public const string TimeToFirstFight = "TimeToFirstFight";
        public const string FightTimeShare = "FightTimeShare";
        public const string LongestDowntime = "LongestDowntime";
        public const string LeadChanges = "LeadChanges";
        public const string Comeback = "Comeback";
        public const string FinalMargin = "FinalMargin";
        public const string MinKillShare = "MinKillShare";
        public const string UnvisitedShare = "UnvisitedShare";
        public const string FightConcentration = "FightConcentration";
        public const string SpawnKillShare = "SpawnKillShare";
        public const string EngagementDistance = "EngagementDistance";
        public const string OutOfBoundsPerMinute = "OutOfBoundsPerMinute";
        public const string FirstBloodWins = "FirstBloodWins";
        public const string Accuracy = "Accuracy";
        public const string PowerUpsPerMinute = "PowerUpsPerMinute";
        public const string FlagPickups = "FlagPickups";
        public const string Captures = "Captures";
        public const string TimeToFirstPickup = "TimeToFirstPickup";
        public const string TimeToFirstCapture = "TimeToFirstCapture";
        public const string HillHoldShare = "HillHoldShare";
        public const string TimeToFirstHold = "TimeToFirstHold";
        public const string HillContestedShare = "HillContestedShare";
        public const string HillsVisited = "HillsVisited";
    }

    public enum SimMetricFormat
    {
        Number,
        Seconds,
        Percent
    }

    /// <summary>How to read a metric: what it measures and the range that usually means "healthy". Bands are rough
    /// starting points for bots; compare variants against each other before trusting absolute values.</summary>
    public sealed class SimMetricInfo
    {
        public string Key;
        public string Group;
        public string Label;
        public string Meaning;
        public SimMetricFormat Format;
        public float HealthyMin;
        public float HealthyMax;

        public bool IsHealthy(float value) => value >= HealthyMin && value <= HealthyMax;
    }

    public static class SimMetricCatalog
    {
        public const string Pacing = "Fun & pacing";
        public const string Map = "Map";
        public const string Balance = "Balance";
        public const string Objective = "Objective";

        private const float Any = float.MaxValue;

        public static readonly IReadOnlyList<SimMetricInfo> All = new[]
        {
            M(SimMetricKeys.Duration, Pacing, "Match length", SimMetricFormat.Seconds, 0f, Any,
                "Game seconds from GO to the end."),
            M(SimMetricKeys.EndedOnScore, Pacing, "Ended on the score limit", SimMetricFormat.Percent, 0.5f, 1f,
                "Share of matches won by reaching the limit rather than the clock. Low = matches drag on until time runs out."),
            M(SimMetricKeys.KillsPerMinute, Pacing, "Kills per minute", SimMetricFormat.Number, 1f, Any,
                "How often someone dies. Very low = little happens; compare variants rather than trusting the number."),
            M(SimMetricKeys.TimeToFirstFight, Pacing, "Time to first fight", SimMetricFormat.Seconds, 0f, 20f,
                "Seconds from GO to the first damage between ships. Long = spawns too far apart or nothing pulls ships together."),
            M(SimMetricKeys.FightTimeShare, Pacing, "Time in a fight", SimMetricFormat.Percent, 0.4f, 0.95f,
                "Share of the match where some ship took damage in the last few seconds. Low = dead air; near 100% = no breathing room."),
            M(SimMetricKeys.LongestDowntime, Pacing, "Longest quiet spell per pilot", SimMetricFormat.Seconds, 0f, 30f,
                "Average, per pilot, of the longest stretch without dealing or taking damage. Long = players left with nothing to do."),
            M(SimMetricKeys.LeadChanges, Pacing, "Lead changes", SimMetricFormat.Number, 1f, Any,
                "How often a different player (or team) took the sole lead. More = more tension."),
            M(SimMetricKeys.Comeback, Pacing, "Comebacks", SimMetricFormat.Percent, 0.2f, 1f,
                "Share of matches where the winner was behind at some point. Low = whoever leads early wins (snowballing)."),
            M(SimMetricKeys.FinalMargin, Pacing, "Final margin", SimMetricFormat.Percent, 0f, 0.5f,
                "(winner − runner-up) ÷ winner. 0 = dead heat, 100% = only the winner scored. Lower = closer finishes."),
            M(SimMetricKeys.MinKillShare, Pacing, "Least involved pilot", SimMetricFormat.Percent, 0.4f, Any,
                "Kills of the pilot with fewest, as a share of an equal split (100% = everyone equal). Low = someone was left out."),

            M(SimMetricKeys.UnvisitedShare, Map, "Unused space", SimMetricFormat.Percent, 0f, 0.35f,
                "Share of the arena nobody flew through. High = dead space; check the occupancy heatmap."),
            M(SimMetricKeys.FightConcentration, Map, "Fight hot spots", SimMetricFormat.Percent, 0f, 0.5f,
                "Share of all fighting that happened in the busiest 10% of the arena. High = one choke point dominates."),
            M(SimMetricKeys.SpawnKillShare, Map, "Spawn kills", SimMetricFormat.Percent, 0f, 0.1f,
                "Share of deaths within a few seconds of (re)spawning. High = spawns are exposed."),
            M(SimMetricKeys.EngagementDistance, Map, "Fight distance", SimMetricFormat.Percent, 0f, Any,
                "Average distance between attacker and victim, as a share of the arena radius. Compare maps: small = knife fights, large = sniping."),
            M(SimMetricKeys.OutOfBoundsPerMinute, Map, "Out of bounds per minute", SimMetricFormat.Number, 0f, 0.5f,
                "How often ships leave the arena. High = bounds too tight or bots don't respect them."),

            M(SimMetricKeys.FirstBloodWins, Balance, "First blood wins", SimMetricFormat.Percent, 0f, 0.6f,
                "Share of matches won by whoever got the first kill. High = early advantage snowballs."),
            M(SimMetricKeys.Accuracy, Balance, "Accuracy", SimMetricFormat.Percent, 0.05f, 0.6f,
                "Shots that hit a ship ÷ shots fired. Compare weapons and difficulties."),
            M(SimMetricKeys.PowerUpsPerMinute, Balance, "Power-ups per minute", SimMetricFormat.Number, 0f, Any,
                "Power-up pickups per minute across all ships."),

            M(SimMetricKeys.FlagPickups, Objective, "Flag pickups", SimMetricFormat.Number, 1f, Any,
                "Times a flag was picked up. 0 = bots never reached a flag (route or AI bug)."),
            M(SimMetricKeys.Captures, Objective, "Captures", SimMetricFormat.Number, 1f, Any,
                "Flags brought home. 0 = the objective never pays off."),
            M(SimMetricKeys.TimeToFirstPickup, Objective, "Time to first pickup", SimMetricFormat.Seconds, 0f, 45f,
                "Seconds until a flag was first taken (match length when never)."),
            M(SimMetricKeys.TimeToFirstCapture, Objective, "Time to first capture", SimMetricFormat.Seconds, 0f, 150f,
                "Seconds until the first capture (match length when never)."),
            M(SimMetricKeys.HillHoldShare, Objective, "Hill held", SimMetricFormat.Percent, 0.4f, 0.9f,
                "King of the Hill: share of live-hill time someone held it alone (scoring). Low = nobody gets there or it is always contested; near 100% = no fight for it."),
            M(SimMetricKeys.TimeToFirstHold, Objective, "Time to first hold", SimMetricFormat.Seconds, 0f, 30f,
                "King of the Hill: seconds until someone first held a hill (match length when never). Long = hills too far from spawns or bots ignore them."),
            M(SimMetricKeys.HillContestedShare, Objective, "Hill contested", SimMetricFormat.Percent, 0.1f, 0.5f,
                "King of the Hill: share of live-hill time rivals shared it. Near 0 = no fights on the hill; high = nobody can ever score."),
            M(SimMetricKeys.HillsVisited, Objective, "Hills used", SimMetricFormat.Number, 1f, Any,
                "King of the Hill: different hills that went live. With Random selection expect 3+ in a full match; 1 = the hill never moved."),
        };

        public static SimMetricInfo Find(string key)
        {
            foreach (var info in All)
            {
                if (info.Key == key)
                    return info;
            }
            return null;
        }

        private static SimMetricInfo M(string key, string group, string label, SimMetricFormat format, float min,
            float max, string meaning) => new()
        {
            Key = key, Group = group, Label = label, Format = format, HealthyMin = min, HealthyMax = max,
            Meaning = meaning
        };
    }
}
