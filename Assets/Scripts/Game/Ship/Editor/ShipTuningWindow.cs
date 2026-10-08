using System;
using System.Collections.Generic;
using System.Linq;
using CQC.Game.Ship.Playtest;
using CQC.Game.Ship.Tuning;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Editor
{
    /// <summary>
    /// Ship Tuning hub: compare every ship's handling side by side, drive the movement harness, watch a live flight
    /// trace, and read scenario results (real vs predicted vs target) with a history of which stat changes produced them.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal sealed class ShipTuningWindow : EditorWindow
    {
        private enum Page { Compare, Live, Results, History }

        private static readonly Color[] s_ShipColours =
        {
            Superficial35Palette.Cyan, Superficial35Palette.Gold, Superficial35Palette.Magenta, Superficial35Palette.Green,
            Superficial35Palette.Orange, Superficial35Palette.Petal, Superficial35Palette.Mint, Superficial35Palette.Red
        };

        private static readonly (string label, ShipScenarioKind kind, string id)[] s_CompareRows =
        {
            ("Top speed", ShipScenarioKind.Accelerate, ShipFlightMetrics.PeakSpeed),
            ("To top speed", ShipScenarioKind.Accelerate, ShipFlightMetrics.TimeToTopSpeed),
            ("Stop time", ShipScenarioKind.Stop, ShipFlightMetrics.StopTime),
            ("Stop distance", ShipScenarioKind.Stop, ShipFlightMetrics.StopDistance),
            ("180° turn", ShipScenarioKind.Turn180, ShipFlightMetrics.TurnTime),
            ("Peak turn rate", ShipScenarioKind.Turn180, ShipFlightMetrics.PeakTurnRate),
            ("Strafe ratio", ShipScenarioKind.Strafe, ShipFlightMetrics.SpeedRatio),
            ("Reverse ratio", ShipScenarioKind.Reverse, ShipFlightMetrics.SpeedRatio),
            ("Turnaround", ShipScenarioKind.Reversal, ShipFlightMetrics.TurnaroundTime),
            ("Dash peak", ShipScenarioKind.Dash, ShipFlightMetrics.DashPeakSpeed),
            ("Dash extra", ShipScenarioKind.Dash, ShipFlightMetrics.DashExtraDistance),
            ("Boost speed", ShipScenarioKind.HoldBoost, ShipFlightMetrics.BoostSpeed),
            ("Boost lasts", ShipScenarioKind.HoldBoost, ShipFlightMetrics.BoostDuration),
            ("Drift speed", ShipScenarioKind.Drift, ShipFlightMetrics.DriftTopSpeed),
            ("Drift carry 1s", ShipScenarioKind.Drift, ShipFlightMetrics.DriftCarry),
            ("Slalom avg speed", ShipScenarioKind.Slalom, ShipFlightMetrics.AverageSpeed),
            ("Response", ShipScenarioKind.Accelerate, ShipFlightMetrics.ResponseTime),
            ("Carve keeps", ShipScenarioKind.Carve, ShipFlightMetrics.CarveSpeedKept),
            ("Turn-at-speed loss", ShipScenarioKind.TurnAtSpeed, ShipFlightMetrics.TurnSpeedLoss),
            ("90° at speed", ShipScenarioKind.TurnAtSpeed, ShipFlightMetrics.TurnAtSpeedTime),
            ("Drift swing", ShipScenarioKind.DriftSteer, ShipFlightMetrics.DriftSwingTime)
        };

        [Serializable]
        private sealed class HistoryEntry
        {
            public string time;
            public string profile;
            public string profileJson;
            public int passed;
            public int total;
            public List<string> lines = new();
            public List<string> changes = new();
        }

        [SerializeField] private Page m_Page;
        [SerializeField] private List<HistoryEntry> m_History = new();
        [SerializeField] private int m_ScenarioIndex;
        private Vector2 m_Scroll;
        private int m_SeenReports;
        private readonly Dictionary<ShipMovementProfile, (string hash, ShipProfileAnalysis analysis)> m_Analyses = new();

        [MenuItem("CQC/Ship Tuning/Ship Tuning Window", priority = 0)]
        public static void Open()
        {
            var window = GetWindow<ShipTuningWindow>();
            window.titleContent = new GUIContent("Ship Tuning");
            window.minSize = new Vector2(420f, 360f);
        }

        private void OnEnable() => EditorApplication.update += Tick;
        private void OnDisable() => EditorApplication.update -= Tick;

        private double m_NextRepaint;

        private void Tick()
        {
            CaptureHistory();
            if (EditorApplication.isPlaying && EditorApplication.timeSinceStartup > m_NextRepaint)
            {
                m_NextRepaint = EditorApplication.timeSinceStartup + 0.1;
                Repaint();
            }
        }

        private void OnGUI()
        {
            DrawToolbar();
            m_Page = (Page)GUILayout.Toolbar((int)m_Page, new[] { "Compare ships", "Live flight", "Results", "History" });
            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            switch (m_Page)
            {
                case Page.Compare: DrawCompare(); break;
                case Page.Live: DrawLive(); break;
                case Page.Results: DrawResults(); break;
                case Page.History: DrawHistory(); break;
            }

            EditorGUILayout.EndScrollView();
        }

        // ---- Toolbar ------------------------------------------------------------------------------------

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (GUILayout.Button("Open harness", EditorStyles.toolbarButton))
                {
                    if (!System.IO.File.Exists(ShipTuningSession.HarnessScenePath))
                        ShipMovementHarnessBuilder.Build();
                    else if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        EditorSceneManager.OpenScene(ShipTuningSession.HarnessScenePath);
                }

                if (GUILayout.Button("Rebuild harness", EditorStyles.toolbarButton))
                    ShipMovementHarnessBuilder.Build();

                GUILayout.FlexibleSpace();

                ShipPlaytestDriver driver = ShipPlaytestDriver.Instance;
                string[] names = ShipPlaytestDriver.ScenarioNames().ToArray();
                m_ScenarioIndex = EditorGUILayout.Popup(m_ScenarioIndex, names, EditorStyles.toolbarPopup, GUILayout.Width(100f));
                using (new EditorGUI.DisabledScope(driver == null))
                {
                    if (GUILayout.Button("Run", EditorStyles.toolbarButton))
                        ShipPlaytestDriver.Run(names[m_ScenarioIndex]);
                }

                if (GUILayout.Button(driver != null && driver.IsRunning ? $"Running {driver.CurrentScenario}…" : "Run all", EditorStyles.toolbarButton))
                {
                    if (driver != null && driver.IsRunning)
                        driver.CancelAll();
                    else
                        ShipTuningSession.FlyInHarness(driver != null ? driver.Ship.MovementProfile : Selection.activeObject as ShipMovementProfile, runAll: true);
                }

                if (GUILayout.Button(EditorApplication.isPlaying ? "Stop" : "Fly", EditorStyles.toolbarButton))
                {
                    if (EditorApplication.isPlaying)
                        EditorApplication.ExitPlaymode();
                    else
                        ShipTuningSession.FlyInHarness(Selection.activeObject as ShipMovementProfile);
                }
            }
        }

        // ---- Compare ------------------------------------------------------------------------------------

        private ShipProfileAnalysis AnalysisFor(ShipMovementProfile profile)
        {
            string hash = EditorJsonUtility.ToJson(profile);
            if (m_Analyses.TryGetValue(profile, out var cached) && cached.hash == hash)
                return cached.analysis;
            ShipProfileAnalysis analysis = ShipProfileAnalysis.Analyze(profile);
            m_Analyses[profile] = (hash, analysis);
            return analysis;
        }

        private void DrawCompare()
        {
            List<ShipMovementProfile> profiles = ShipTuningSession.AllProfiles().ToList();
            if (profiles.Count == 0)
            {
                EditorGUILayout.HelpBox("No ShipMovementProfile assets found.", MessageType.Info);
                return;
            }

            var analyses = profiles.Select(AnalysisFor).ToList();

            // Header row: ship names in their graph colours; click to select.
            const float labelWidth = 120f;
            float column = Mathf.Max(70f, (position.width - labelWidth - 30f) / profiles.Count);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Simulated", EditorStyles.miniBoldLabel, GUILayout.Width(labelWidth));
                for (int i = 0; i < profiles.Count; i++)
                {
                    var style = new GUIStyle(EditorStyles.miniButton) { normal = { textColor = ShipColour(i) } };
                    if (GUILayout.Button(profiles[i].name, style, GUILayout.Width(column)))
                        Selection.activeObject = profiles[i];
                }
            }

            foreach (var row in s_CompareRows)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(row.label, EditorStyles.miniLabel, GUILayout.Width(labelWidth));
                    var values = analyses.Select(a => a.Metric(row.kind, row.id)).ToList();
                    float min = values.Where(v => !float.IsNaN(v)).DefaultIfEmpty(0f).Min();
                    float max = values.Where(v => !float.IsNaN(v)).DefaultIfEmpty(1f).Max();
                    for (int i = 0; i < profiles.Count; i++)
                    {
                        analyses[i].TryMetric(row.kind, row.id, out ShipFlightMetric metric);
                        Rect cell = GUILayoutUtility.GetRect(column, 16f, GUILayout.Width(column));
                        float fraction = max > min ? Mathf.InverseLerp(min, max, values[i]) : 1f;
                        Color bar = metric.hasTarget && !metric.Passed ? Superficial35Palette.Wine : Superficial35Palette.Plum;
                        EditorGUI.DrawRect(new Rect(cell.x, cell.y + 1f, cell.width * Mathf.Max(0.05f, fraction), cell.height - 2f), bar);
                        GUI.Label(cell, " " + metric.Format(values[i]), EditorStyles.miniLabel);
                    }
                }
            }

            EditorGUILayout.Space(8f);
            CompareGraph("Accelerate & stop (u/s)", analyses, ShipScenarioKind.Stop, ShipProfileAnalysis.Speed, profiles);
            CompareGraph("180° turn (heading °)", analyses, ShipScenarioKind.Turn180, ShipProfileAnalysis.Heading, profiles);
            CompareGraph("Dash (u/s)", analyses, ShipScenarioKind.Dash, ShipProfileAnalysis.Speed, profiles);
            CompareGraph("Carve: 90° stick swing at speed (u/s)", analyses, ShipScenarioKind.Carve, ShipProfileAnalysis.Speed, profiles);
            CompareGraph("Carve path (top-down)", analyses, ShipScenarioKind.Carve, ShipProfileAnalysis.Path, profiles, equalAspect: true);
            CompareGraph("Slalom path (top-down)", analyses, ShipScenarioKind.Slalom, ShipProfileAnalysis.Path, profiles, equalAspect: true);
        }

        private static Color ShipColour(int index) => s_ShipColours[index % s_ShipColours.Length];

        private static void CompareGraph(string title, List<ShipProfileAnalysis> analyses, ShipScenarioKind kind,
            Func<IReadOnlyList<ShipFlightSample>, List<Vector2>> map, List<ShipMovementProfile> profiles, bool equalAspect = false)
        {
            var series = new List<GraphSeries>();
            for (int i = 0; i < analyses.Count; i++)
                series.Add(new GraphSeries(profiles[i].name, map(analyses[i].Samples[kind]), ShipColour(i)));

            Rect range = ShipFlightGraph.Bounds(series, new Rect(0f, 0f, 1f, 1f));
            if (!equalAspect)
                range.yMin = Mathf.Min(0f, range.yMin);
            Rect rect = GUILayoutUtility.GetRect(10f, 160f, GUILayout.ExpandWidth(true));
            ShipFlightGraph.Draw(rect, title, equalAspect ? "" : "s", "", range, series, null, equalAspect);
            EditorGUILayout.Space(4f);
        }

        // ---- Live ---------------------------------------------------------------------------------------

        private void DrawLive()
        {
            ShipPlaytestDriver driver = ShipPlaytestDriver.Instance;
            if (!EditorApplication.isPlaying || driver == null || driver.Ship == null)
            {
                EditorGUILayout.HelpBox("Press Fly (toolbar) to open the movement harness in Play Mode, then fly with a gamepad. " +
                                        "The last 6 seconds of flight are graphed here.", MessageType.Info);
                return;
            }

            ShipMovement ship = driver.Ship;
            ShipMovementProfile profile = ship.MovementProfile;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Flying {profile.name}", EditorStyles.boldLabel);
                if (GUILayout.Button("Select profile", EditorStyles.miniButton, GUILayout.Width(100f)))
                    Selection.activeObject = profile;
            }

            EditorGUILayout.LabelField($"Speed {ship.Speed:0.0} u/s   Energy {ship.Energy01 * 100f:0}%   FA {(ship.FlightAssistOn ? "on" : "off")}   {(ship.IsDashing ? "DASH" : ship.IsBoosting ? "BOOST" : "")}");

            IReadOnlyList<ShipFlightSample> trace = driver.LiveTrace;
            if (trace.Count < 2)
                return;

            float end = trace[trace.Count - 1].time;
            List<Vector2> Shift(List<Vector2> points)
            {
                for (int i = 0; i < points.Count; i++)
                    points[i] = new Vector2(points[i].x - end, points[i].y);
                return points;
            }

            LiveGraph("Speed (u/s)", Shift(ShipProfileAnalysis.Speed(trace)), Superficial35Palette.Cyan,
                new GraphMarker("top", profile.topSpeed, false, Superficial35Palette.Violet),
                new GraphMarker("boost", profile.topSpeed * profile.boostSpeedMultiplier, false, Superficial35Palette.Orange));
            LiveGraph("Turn rate (°/s)", Shift(ShipProfileAnalysis.TurnRate(trace)), Superficial35Palette.Magenta,
                new GraphMarker("max", profile.maxTurnRate, false, Superficial35Palette.Violet));
            LiveGraph("Energy (%)", Shift(ShipProfileAnalysis.Energy(trace)), Superficial35Palette.Green);
            LiveGraph("Path (last 6s, top-down)", ShipProfileAnalysis.Path(trace), Superficial35Palette.Gold, equalAspect: true);
        }

        private static void LiveGraph(string title, List<Vector2> points, Color colour, params GraphMarker[] markers) =>
            LiveGraph(title, points, colour, false, markers);

        private static void LiveGraph(string title, List<Vector2> points, Color colour, bool equalAspect, params GraphMarker[] markers)
        {
            var series = new[] { new GraphSeries(null, points, colour) };
            Rect range = ShipFlightGraph.Bounds(series, new Rect(0f, 0f, 1f, 1f));
            if (!equalAspect)
            {
                range.yMin = Mathf.Min(0f, range.yMin);
                foreach (GraphMarker marker in markers)
                    range.yMax = Mathf.Max(range.yMax, marker.Value * 1.08f);
            }

            Rect rect = GUILayoutUtility.GetRect(10f, 130f, GUILayout.ExpandWidth(true));
            ShipFlightGraph.Draw(rect, title, equalAspect ? "" : "s", "", range, series, markers, equalAspect);
            EditorGUILayout.Space(3f);
        }

        // ---- Results ------------------------------------------------------------------------------------

        private void DrawResults()
        {
            ShipPlaytestDriver driver = ShipPlaytestDriver.Instance;
            if (driver == null || driver.Reports.Count == 0)
            {
                EditorGUILayout.HelpBox("No harness results yet. Press Run all. Each scenario is flown on the real ship and compared " +
                                        "with the offline prediction; reports are also written to Temp/ShipPlaytest/.", MessageType.Info);
                return;
            }

            ShipMovementProfile profile = driver.Ship.MovementProfile;
            foreach (ShipPlaytestReport report in driver.Reports)
            {
                Color tint = report.real.Passed ? Superficial35Palette.Green : Superficial35Palette.Red;
                var header = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = tint } };
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(report.scenario, header, GUILayout.Width(120f));
                    Color errTint = report.maxPositionError < 0.1f ? Superficial35Palette.Mist : Superficial35Palette.Gold;
                    var errStyle = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = errTint } };
                    GUILayout.Label($"sim vs real: pos Δ {report.maxPositionError:0.###}u, speed Δ {report.maxSpeedError:0.###}u/s", errStyle);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("metric", EditorStyles.miniBoldLabel, GUILayout.Width(180f));
                    GUILayout.Label("real", EditorStyles.miniBoldLabel, GUILayout.Width(70f));
                    GUILayout.Label("predicted", EditorStyles.miniBoldLabel, GUILayout.Width(70f));
                    GUILayout.Label("stats say", EditorStyles.miniBoldLabel, GUILayout.Width(70f));
                    GUILayout.Label("target", EditorStyles.miniBoldLabel, GUILayout.Width(70f));
                }

                foreach (ShipFlightMetric metric in report.real.metrics)
                {
                    report.sim.TryGet(metric.id, out ShipFlightMetric sim);
                    var style = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = metric.Passed ? Superficial35Palette.Ice : Superficial35Palette.Red } };
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(metric.label, style, GUILayout.Width(180f));
                        GUILayout.Label(metric.Format(metric.value), style, GUILayout.Width(70f));
                        GUILayout.Label(sim.Format(sim.value), EditorStyles.miniLabel, GUILayout.Width(70f));
                        GUILayout.Label(metric.Format(metric.expected), EditorStyles.miniLabel, GUILayout.Width(70f));
                        GUILayout.Label(metric.hasTarget ? (metric.higherIsBetter ? "≥ " : "≤ ") + metric.Format(metric.target) : "—", EditorStyles.miniLabel, GUILayout.Width(70f));
                    }
                }

                EditorGUILayout.Space(4f);
            }

            if (GUILayout.Button("Select profile"))
                Selection.activeObject = profile;
        }

        // ---- History ------------------------------------------------------------------------------------

        private void CaptureHistory()
        {
            ShipPlaytestDriver driver = ShipPlaytestDriver.Instance;
            if (driver == null)
            {
                m_SeenReports = 0;
                return;
            }

            if (driver.IsRunning || driver.Reports.Count == m_SeenReports)
                return;

            if (driver.Reports.Count < m_SeenReports)
                m_SeenReports = 0;

            m_SeenReports = driver.Reports.Count;
            ShipMovementProfile profile = driver.Ship.MovementProfile;
            var entry = new HistoryEntry
            {
                time = DateTime.Now.ToString("HH:mm:ss"),
                profile = profile.name,
                profileJson = EditorJsonUtility.ToJson(profile)
            };

            foreach (ShipPlaytestReport report in driver.Reports)
            {
                entry.total++;
                if (report.real.Passed)
                    entry.passed++;
                entry.lines.Add(report.real.ToSummary());
            }

            HistoryEntry previous = m_History.LastOrDefault(h => h.profile == entry.profile);
            if (previous != null)
                entry.changes = Diff(previous.profileJson, entry.profileJson);

            m_History.Add(entry);
            if (m_History.Count > 30)
                m_History.RemoveAt(0);
            Repaint();
        }

        private static List<string> Diff(string beforeJson, string afterJson)
        {
            var changes = new List<string>();
            var before = CreateInstance<ShipMovementProfile>();
            var after = CreateInstance<ShipMovementProfile>();
            try
            {
                EditorJsonUtility.FromJsonOverwrite(beforeJson, before);
                EditorJsonUtility.FromJsonOverwrite(afterJson, after);
                var a = new SerializedObject(before);
                var b = new SerializedObject(after);
                SerializedProperty iterator = b.GetIterator();
                while (iterator.NextVisible(true))
                {
                    if (iterator.propertyType is not (SerializedPropertyType.Float or SerializedPropertyType.Boolean or SerializedPropertyType.Integer))
                        continue;
                    SerializedProperty old = a.FindProperty(iterator.propertyPath);
                    if (old == null || SerializedProperty.DataEquals(old, iterator))
                        continue;
                    changes.Add(iterator.propertyType == SerializedPropertyType.Float
                        ? $"{iterator.displayName}: {old.floatValue:0.###} → {iterator.floatValue:0.###}"
                        : $"{iterator.displayName}: {old.boolValue} → {iterator.boolValue}");
                }
            }
            finally
            {
                DestroyImmediate(before);
                DestroyImmediate(after);
            }

            return changes;
        }

        private void DrawHistory()
        {
            if (m_History.Count == 0)
            {
                EditorGUILayout.HelpBox("Each completed harness run is recorded here with the stat changes since the previous run of that ship.", MessageType.Info);
                return;
            }

            for (int i = m_History.Count - 1; i >= 0; i--)
            {
                HistoryEntry entry = m_History[i];
                Color tint = entry.passed == entry.total ? Superficial35Palette.Green : Superficial35Palette.Gold;
                var header = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = tint } };
                GUILayout.Label($"{entry.time}  {entry.profile}  {entry.passed}/{entry.total} scenarios on target", header);
                if (entry.changes.Count > 0)
                    GUILayout.Label("Changed: " + string.Join(", ", entry.changes), EditorStyles.wordWrappedMiniLabel);
                foreach (string line in entry.lines)
                    GUILayout.Label(line, EditorStyles.wordWrappedMiniLabel);

                using (new EditorGUILayout.HorizontalScope())
                {
                    var profile = ShipTuningSession.AllProfiles(true).FirstOrDefault(p => p.name == entry.profile);
                    using (new EditorGUI.DisabledScope(profile == null))
                    {
                        if (GUILayout.Button("Restore these stats", EditorStyles.miniButton, GUILayout.Width(140f)))
                        {
                            Undo.RecordObject(profile, "Restore tuning from history");
                            EditorJsonUtility.FromJsonOverwrite(entry.profileJson, profile);
                            EditorUtility.SetDirty(profile);
                        }
                    }
                }

                EditorGUILayout.Space(6f);
            }
        }
    }
}
