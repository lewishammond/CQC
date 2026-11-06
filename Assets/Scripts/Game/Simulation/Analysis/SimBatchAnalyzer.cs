using System;
using System.Collections.Generic;

namespace CQC.Game.Simulation.Analysis
{
    [Serializable]
    public sealed class SimMetricStat
    {
        public string Key;
        public int Count;
        public float Mean;
        public float Sd;
        /// <summary>Half-width of the 95% confidence interval of the mean.</summary>
        public float Ci95;
        public float Min;
        public float Max;
    }

    [Serializable]
    public sealed class SimWinRate
    {
        /// <summary>"Slot", "Ship", "Difficulty" or "Team".</summary>
        public string Group;
        public string Key;
        public int Wins;
        public int Games;
        public float Rate;
        /// <summary>Wilson 95% interval.</summary>
        public float Low;
        public float High;
    }

    [Serializable]
    public sealed class SimMatchup
    {
        public string ShipA;
        public string ShipB;
        /// <summary>Pairings where a ShipA pilot finished above a ShipB pilot.</summary>
        public int AWins;
        public int Games;
        public float Rate;
    }

    [Serializable]
    public sealed class SimFlagCount
    {
        public string Code;
        public SimFlagSeverity Severity;
        /// <summary>Runs with at least one of these flags.</summary>
        public int Runs;
        public string Example;
    }

    [Serializable]
    public sealed class SimVariantSummary
    {
        public string Name;
        public int Index;
        public string Map;
        public string Mode;
        public int Runs;
        public int FailedRuns;
        public List<SimMetricStat> Metrics = new();
        public List<SimWinRate> WinRates = new();
        public List<SimMatchup> Matchups = new();
        public List<SimFlagCount> Flags = new();
        public int HeatmapCells;
        public float[] Occupancy;
        public float[] Fights;
        public float[] Deaths;
        public float ArenaX;
        public float ArenaY;
        public float ArenaRadius;
    }

    [Serializable]
    public sealed class SimComparison
    {
        public string Variant;
        public string Baseline;
        public string Key;
        public float BaselineMean;
        public float VariantMean;
        public float Diff;
        /// <summary>The difference is bigger than twice its standard error: probably real, not noise.</summary>
        public bool Likely;
    }

    [Serializable]
    public sealed class SimBatchSummary
    {
        public string Batch;
        public string CreatedUtc;
        public List<SimVariantSummary> Variants = new();
        public List<SimComparison> Comparisons = new();
    }

    /// <summary>Combines many runs into per-variant averages, win rates and flag counts, and compares each variant
    /// with the first (the baseline).</summary>
    public static class SimBatchAnalyzer
    {
        public static SimBatchSummary Summarize(string batch, IReadOnlyList<SimRun> runs,
            IReadOnlyList<SimRunMetrics> metrics, string createdUtc)
        {
            var summary = new SimBatchSummary { Batch = batch, CreatedUtc = createdUtc };
            var byVariant = new SortedDictionary<int, List<int>>();
            for (int i = 0; i < runs.Count; i++)
            {
                int v = runs[i].Info.VariantIndex;
                if (!byVariant.TryGetValue(v, out var list))
                    byVariant[v] = list = new List<int>();
                list.Add(i);
            }

            foreach (var pair in byVariant)
                summary.Variants.Add(SummarizeVariant(runs, metrics, pair.Value));

            if (summary.Variants.Count > 1)
            {
                var baseline = summary.Variants[0];
                for (int v = 1; v < summary.Variants.Count; v++)
                    Compare(baseline, summary.Variants[v], summary.Comparisons);
            }
            return summary;
        }

        private static SimVariantSummary SummarizeVariant(IReadOnlyList<SimRun> runs, IReadOnlyList<SimRunMetrics> metrics,
            List<int> indices)
        {
            var first = runs[indices[0]];
            var variant = new SimVariantSummary
            {
                Name = first.Info.Variant, Index = first.Info.VariantIndex, Map = first.Info.Map, Mode = first.Info.Mode,
                Runs = indices.Count, ArenaX = first.ArenaX, ArenaY = first.ArenaY, ArenaRadius = first.ArenaRadius
            };

            var values = new Dictionary<string, List<float>>();
            var wins = new Dictionary<(string group, string key), (int wins, int games)>();
            var matchups = new Dictionary<(string a, string b), (int aWins, int games)>();
            var flagRuns = new Dictionary<string, SimFlagCount>();

            foreach (int i in indices)
            {
                var run = runs[i];
                var m = metrics[i];
                if (run.Info.EndReason == SimEndReason.Failed)
                    variant.FailedRuns++;

                foreach (var metric in m.Values)
                {
                    if (!values.TryGetValue(metric.Key, out var list))
                        values[metric.Key] = list = new List<float>();
                    list.Add(metric.Value);
                }

                AddHeatmaps(variant, m);

                if (!string.IsNullOrEmpty(run.Winner))
                {
                    foreach (var pilot in m.Pilots)
                    {
                        Count(wins, "Slot", (pilot.Slot + 1).ToString(), pilot.Won);
                        Count(wins, "Ship", pilot.Ship, pilot.Won);
                        Count(wins, "Difficulty", DifficultyName(pilot.Difficulty), pilot.Won);
                        if (pilot.Team != 0)
                            Count(wins, "Team", pilot.Team == 1 ? "A" : "B", pilot.Won);
                    }
                    CountMatchups(run, m, matchups);
                }

                var seen = new HashSet<string>();
                foreach (var flag in m.Flags)
                {
                    if (!flagRuns.TryGetValue(flag.Code, out var count))
                        flagRuns[flag.Code] = count = new SimFlagCount
                        {
                            Code = flag.Code, Severity = flag.Severity,
                            Example = $"run {run.Info.Repetition + 1}: {flag.Message}"
                        };
                    if (seen.Add(flag.Code))
                        count.Runs++;
                }
            }

            foreach (var info in SimMetricCatalog.All)
            {
                if (values.TryGetValue(info.Key, out var list))
                    variant.Metrics.Add(Stat(info.Key, list));
            }

            foreach (var pair in wins)
            {
                Wilson(pair.Value.wins, pair.Value.games, out float low, out float high);
                variant.WinRates.Add(new SimWinRate
                {
                    Group = pair.Key.group, Key = pair.Key.key, Wins = pair.Value.wins, Games = pair.Value.games,
                    Rate = pair.Value.games > 0 ? pair.Value.wins / (float)pair.Value.games : 0f, Low = low, High = high
                });
            }
            variant.WinRates.Sort((a, b) => a.Group != b.Group ? string.CompareOrdinal(a.Group, b.Group)
                : string.CompareOrdinal(a.Key, b.Key));

            foreach (var pair in matchups)
                variant.Matchups.Add(new SimMatchup
                {
                    ShipA = pair.Key.a, ShipB = pair.Key.b, AWins = pair.Value.aWins, Games = pair.Value.games,
                    Rate = pair.Value.games > 0 ? pair.Value.aWins / (float)pair.Value.games : 0f
                });

            variant.Flags.AddRange(flagRuns.Values);
            variant.Flags.Sort((a, b) => b.Severity != a.Severity ? b.Severity.CompareTo(a.Severity) : b.Runs.CompareTo(a.Runs));
            return variant;
        }

        private static void CountMatchups(SimRun run, SimRunMetrics m, Dictionary<(string, string), (int, int)> matchups)
        {
            var pilots = m.Pilots;
            for (int i = 0; i < pilots.Count; i++)
            {
                for (int j = i + 1; j < pilots.Count; j++)
                {
                    var a = pilots[i];
                    var b = pilots[j];
                    if (a.Ship == b.Ship || (a.Team != 0 && a.Team == b.Team))
                        continue;
                    float sa = run.Info.TeamBased ? (a.Won ? 1f : 0f) : a.Score;
                    float sb = run.Info.TeamBased ? (b.Won ? 1f : 0f) : b.Score;
                    if (sa == sb)
                        continue;
                    // Store with the ships in a fixed order so A-vs-B and B-vs-A pool together.
                    bool aFirst = string.CompareOrdinal(a.Ship, b.Ship) < 0;
                    var key = aFirst ? (a.Ship, b.Ship) : (b.Ship, a.Ship);
                    bool firstWon = aFirst ? sa > sb : sb > sa;
                    matchups.TryGetValue(key, out var count);
                    matchups[key] = (count.Item1 + (firstWon ? 1 : 0), count.Item2 + 1);
                }
            }
        }

        private static void AddHeatmaps(SimVariantSummary variant, SimRunMetrics m)
        {
            if (m.Occupancy == null)
                return;
            if (variant.Occupancy == null)
            {
                variant.HeatmapCells = m.HeatmapCells;
                variant.Occupancy = new float[m.Occupancy.Length];
                variant.Fights = new float[m.Fights.Length];
                variant.Deaths = new float[m.Deaths.Length];
            }
            if (variant.Occupancy.Length != m.Occupancy.Length)
                return;
            for (int c = 0; c < m.Occupancy.Length; c++)
            {
                variant.Occupancy[c] += m.Occupancy[c];
                variant.Fights[c] += m.Fights[c];
                variant.Deaths[c] += m.Deaths[c];
            }
        }

        private static void Compare(SimVariantSummary baseline, SimVariantSummary variant, List<SimComparison> results)
        {
            foreach (var b in baseline.Metrics)
            {
                var v = variant.Metrics.Find(x => x.Key == b.Key);
                if (v == null)
                    continue;
                float se = MathF.Sqrt(Sq(b.Sd) / Math.Max(1, b.Count) + Sq(v.Sd) / Math.Max(1, v.Count));
                float diff = v.Mean - b.Mean;
                results.Add(new SimComparison
                {
                    Variant = variant.Name, Baseline = baseline.Name, Key = b.Key, BaselineMean = b.Mean,
                    VariantMean = v.Mean, Diff = diff,
                    Likely = b.Count > 1 && v.Count > 1 && MathF.Abs(diff) > 2f * se && diff != 0f
                });
            }
        }

        public static SimMetricStat Stat(string key, List<float> values)
        {
            int n = values.Count;
            float mean = 0f, min = float.MaxValue, max = float.MinValue;
            foreach (float x in values)
            {
                mean += x;
                min = MathF.Min(min, x);
                max = MathF.Max(max, x);
            }
            mean /= n;
            float var = 0f;
            foreach (float x in values)
                var += Sq(x - mean);
            float sd = n > 1 ? MathF.Sqrt(var / (n - 1)) : 0f;
            return new SimMetricStat
            {
                Key = key, Count = n, Mean = mean, Sd = sd, Ci95 = n > 1 ? 1.96f * sd / MathF.Sqrt(n) : 0f, Min = min,
                Max = max
            };
        }

        /// <summary>Wilson score interval (95%) for <paramref name="wins"/> out of <paramref name="games"/>.</summary>
        public static void Wilson(int wins, int games, out float low, out float high)
        {
            if (games <= 0)
            {
                low = 0f;
                high = 1f;
                return;
            }
            const float z = 1.96f;
            float p = wins / (float)games;
            float denom = 1f + z * z / games;
            float centre = (p + z * z / (2f * games)) / denom;
            float half = z * MathF.Sqrt(p * (1f - p) / games + z * z / (4f * games * games)) / denom;
            low = MathF.Max(0f, centre - half);
            high = MathF.Min(1f, centre + half);
        }

        private static void Count(Dictionary<(string, string), (int, int)> wins, string group, string key, bool won)
        {
            wins.TryGetValue((group, key), out var count);
            wins[(group, key)] = (count.Item1 + (won ? 1 : 0), count.Item2 + 1);
        }

        public static string DifficultyName(int level) => level switch { 0 => "Easy", 1 => "Normal", 2 => "Hard", _ => level.ToString() };

        private static float Sq(float x) => x * x;
    }
}
