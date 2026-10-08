using System;
using System.Collections.Generic;
using System.IO;
using CQC.Game.Ship.Playtest;
using CQC.Game.Ship.Tuning;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Editor
{
    /// <summary>Every built-in scenario flown offline for one profile, plus helpers to turn samples into graph lines.</summary>
    internal sealed class ShipProfileAnalysis
    {
        public readonly Dictionary<ShipScenarioKind, List<ShipFlightSample>> Samples = new();
        public readonly Dictionary<ShipScenarioKind, ShipScenarioResult> Results = new();

        public static ShipProfileAnalysis Analyze(ShipMovementProfile profile)
        {
            var analysis = new ShipProfileAnalysis();
            foreach (ShipFlightScenario scenario in ShipFlightScenarios.All)
            {
                if (scenario.RequiresWorld)
                    continue;
                List<ShipFlightSample> samples = ShipFlightSimulator.Run(profile, scenario);
                analysis.Samples[scenario.Kind] = samples;
                analysis.Results[scenario.Kind] = ShipFlightMetrics.Evaluate(scenario, samples, profile, "sim");
            }

            return analysis;
        }

        public float Metric(ShipScenarioKind kind, string id) => Results.TryGetValue(kind, out ShipScenarioResult result) ? result.Get(id) : float.NaN;

        public bool TryMetric(ShipScenarioKind kind, string id, out ShipFlightMetric metric)
        {
            metric = default;
            return Results.TryGetValue(kind, out ShipScenarioResult result) && result.TryGet(id, out metric);
        }

        public static List<Vector2> Speed(IReadOnlyList<ShipFlightSample> samples) => Map(samples, s => new Vector2(s.time, s.Speed));
        public static List<Vector2> VelocityX(IReadOnlyList<ShipFlightSample> samples) => Map(samples, s => new Vector2(s.time, s.velocity.x));
        public static List<Vector2> Heading(IReadOnlyList<ShipFlightSample> samples) => Map(samples, s => new Vector2(s.time, Mathf.Abs(s.heading)));
        public static List<Vector2> TurnRate(IReadOnlyList<ShipFlightSample> samples) => Map(samples, s => new Vector2(s.time, Mathf.Abs(s.angularVelocity)));
        public static List<Vector2> Energy(IReadOnlyList<ShipFlightSample> samples) => Map(samples, s => new Vector2(s.time, s.energy01 * 100f));
        public static List<Vector2> Path(IReadOnlyList<ShipFlightSample> samples) => Map(samples, s => s.position);

        private static List<Vector2> Map(IReadOnlyList<ShipFlightSample> samples, Func<ShipFlightSample, Vector2> map)
        {
            var points = new List<Vector2>(samples?.Count ?? 0);
            if (samples == null)
                return points;
            foreach (ShipFlightSample sample in samples)
                points.Add(map(sample));
            return points;
        }
    }

    /// <summary>Latest real (harness) flights per scenario: live from the driver in Play Mode, else from Temp/ShipPlaytest reports.</summary>
    [AutoStaticsCleanup]
    internal static partial class ShipPlaytestReports
    {
        private static readonly Dictionary<string, (DateTime written, ShipPlaytestReport report)> s_FileCache = new();

        public static ShipPlaytestReport Latest(ShipMovementProfile profile, ShipScenarioKind kind)
        {
            string scenario = kind.ToString();
            ShipPlaytestDriver driver = ShipPlaytestDriver.Instance;
            if (driver != null)
            {
                for (int i = driver.Reports.Count - 1; i >= 0; i--)
                {
                    ShipPlaytestReport report = driver.Reports[i];
                    if (report.scenario == scenario && report.profile == profile.name)
                        return report;
                }
            }

            ShipPlaytestReport fromFile = Load(scenario);
            return fromFile != null && fromFile.profile == profile.name ? fromFile : null;
        }

        private static ShipPlaytestReport Load(string scenario)
        {
            string path = System.IO.Path.Combine(ShipPlaytestDriver.ReportDirectory, scenario + ".json");
            if (!File.Exists(path))
                return null;

            DateTime written = File.GetLastWriteTimeUtc(path);
            if (s_FileCache.TryGetValue(path, out var cached) && cached.written == written)
                return cached.report;

            try
            {
                ShipPlaytestReport report = JsonUtility.FromJson<ShipPlaytestReport>(File.ReadAllText(path));
                s_FileCache[path] = (written, report);
                return report;
            }
            catch (Exception exception) when (exception is IOException or ArgumentException)
            {
                return null;
            }
        }
    }
}
