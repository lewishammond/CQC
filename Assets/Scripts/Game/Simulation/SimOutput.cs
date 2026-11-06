using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CQC.Game.Simulation.Analysis;
using UnityEngine;

namespace CQC.Game.Simulation
{
    /// <summary>Writes simulation results to disk: per run run.json, metrics.json, events.ndjson and samples.csv;
    /// per batch summary.json, flags.md and report.html.</summary>
    public static class SimOutput
    {
        public const string RootFolderName = "SimResults";

        /// <summary>SimResults/&lt;batch&gt;/&lt;yyyyMMdd-HHmmss&gt; next to the Assets folder.</summary>
        public static string CreateBatchFolder(string batchName)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", RootFolderName));
            string folder = Path.Combine(root, Sanitize(batchName), DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(folder);
            return folder;
        }

        public static string RunFolderName(SimRun run) => $"v{run.Info.VariantIndex + 1}-r{run.Info.Repetition + 1:00}";

        public static void WriteRun(string batchFolder, SimRun run, SimRunMetrics metrics)
        {
            string folder = Path.Combine(batchFolder, "runs", RunFolderName(run));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "run.json"), JsonUtility.ToJson(run));
            File.WriteAllText(Path.Combine(folder, "metrics.json"), JsonUtility.ToJson(metrics, true));

            var events = new StringBuilder();
            foreach (var e in run.Events)
                events.Append(JsonUtility.ToJson(new NamedEvent(e))).Append('\n');
            File.WriteAllText(Path.Combine(folder, "events.ndjson"), events.ToString());

            var csv = new StringBuilder("t,pilot,x,y,vx,vy,heading,health01,alive\n");
            var inv = CultureInfo.InvariantCulture;
            foreach (var s in run.Samples)
                csv.Append(s.T.ToString("0.##", inv)).Append(',').Append(s.Pilot).Append(',')
                    .Append(s.X.ToString("0.##", inv)).Append(',').Append(s.Y.ToString("0.##", inv)).Append(',')
                    .Append(s.Vx.ToString("0.##", inv)).Append(',').Append(s.Vy.ToString("0.##", inv)).Append(',')
                    .Append(s.Heading.ToString("0", inv)).Append(',').Append(s.Health01.ToString("0.##", inv)).Append(',')
                    .Append(s.Alive ? 1 : 0).Append('\n');
            File.WriteAllText(Path.Combine(folder, "samples.csv"), csv.ToString());
        }

        public static void WriteBatch(string batchFolder, SimBatchSummary summary, IReadOnlyList<SimRun> runs,
            IReadOnlyList<SimRunMetrics> metrics)
        {
            string json = JsonUtility.ToJson(summary);
            File.WriteAllText(Path.Combine(batchFolder, "summary.json"), JsonUtility.ToJson(summary, true));

            var entries = new List<SimReportWriter.RunEntry>();
            for (int i = 0; i < runs.Count; i++)
                entries.Add(new SimReportWriter.RunEntry("runs/" + RunFolderName(runs[i]), runs[i], metrics[i]));
            File.WriteAllText(Path.Combine(batchFolder, "flags.md"), SimReportWriter.FlagsMarkdown(summary, entries));
            File.WriteAllText(Path.Combine(batchFolder, "report.html"), SimReportWriter.Html(summary, json));
        }

        public static string Sanitize(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in string.IsNullOrWhiteSpace(name) ? "Batch" : name)
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.ToString();
        }

        /// <summary>events.ndjson line: the event with its type spelled out.</summary>
        [Serializable]
        private struct NamedEvent
        {
            public float t;
            public string type;
            public int a;
            public int b;
            public float x;
            public float y;
            public float value;
            public float distance;
            public string text;

            public NamedEvent(SimEvent e)
            {
                t = e.T;
                type = e.Type.ToString();
                a = e.A;
                b = e.B;
                x = e.X;
                y = e.Y;
                value = e.Value;
                distance = e.Distance;
                text = e.Text;
            }
        }
    }
}
