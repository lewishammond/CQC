using System.Collections.Generic;
using CQC.Game.Ship.Playtest;
using CQC.Game.Ship.Tuning;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Ship.Editor
{
    /// <summary>
    /// Designer-facing inspector for <see cref="ShipMovementProfile"/>: plain-language feel sliders, at-a-glance
    /// numbers checked against the ship's targets, and live response graphs simulated from the exact runtime solver.
    /// Pin a ghost to A/B a change; the latest real harness flight overlays the prediction as dots.
    /// </summary>
    [CustomEditor(typeof(ShipMovementProfile))]
    [NoAutoStaticsCleanup]
    internal sealed class ShipMovementProfileEditor : UnityEditor.Editor
    {
        private enum GraphTab { Speed, Turning, Strafe, DashBoost, Drift, Personality, Paths }

        private static readonly string[] s_TabNames = { "Speed", "Turning", "Strafe", "Dash & Boost", "Drift", "Personality", "Paths" };
        private const float k_GraphHeight = 170f;
        private const string k_TabKey = "CQC.ShipTuning.Tab";
        private const string k_RawKey = "CQC.ShipTuning.RawOpen";

        private ShipProfileAnalysis m_Analysis;
        private ShipProfileAnalysis m_Ghost;
        private string m_GhostLabel;
        private string m_LastHash;
        private GUIStyle m_ChipValue;
        private GUIStyle m_ChipLabel;
        private GUIStyle m_LowStyle;
        private GUIStyle m_HighStyle;

        private ShipMovementProfile Profile => (ShipMovementProfile)target;

        private GraphTab Tab
        {
            get => (GraphTab)SessionState.GetInt(k_TabKey, 0);
            set => SessionState.SetInt(k_TabKey, (int)value);
        }

        public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;

        public override void OnInspectorGUI()
        {
            EnsureStyles();
            RefreshAnalysis();

            DrawPlayModeBanner();
            DrawToolbar();
            EditorGUILayout.Space(4f);
            DrawFeelSliders();
            EditorGUILayout.Space(6f);
            DrawChips();
            EditorGUILayout.Space(6f);
            DrawGraphs();
            EditorGUILayout.Space(6f);
            DrawRawStats();
        }

        private void RefreshAnalysis()
        {
            string hash = EditorJsonUtility.ToJson(Profile);
            if (m_Analysis != null && hash == m_LastHash)
                return;
            m_LastHash = hash;
            m_Analysis = ShipProfileAnalysis.Analyze(Profile);
        }

        // ---- Header -------------------------------------------------------------------------------------

        private void DrawPlayModeBanner()
        {
            if (!EditorApplication.isPlaying)
                return;

            bool changed = ShipTuningSession.ChangedSincePlay(Profile);
            EditorGUILayout.HelpBox(changed
                ? "Live tuning: changes apply to flying ships instantly and are KEPT after Play Mode."
                : "Live tuning: changes apply to flying ships instantly and are kept after Play Mode.", MessageType.Info);
            if (changed && GUILayout.Button("Revert to values from before Play"))
                ShipTuningSession.RevertToPrePlay(Profile);
        }

        private void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent(EditorApplication.isPlaying ? "Fly this" : "Fly in harness", "Open the movement harness with this profile on the test ship."), EditorStyles.miniButtonLeft))
                    ShipTuningSession.FlyInHarness(Profile);
                if (GUILayout.Button(new GUIContent("Run scenarios", "Fly every scripted manoeuvre on the real ship and compare with the prediction."), EditorStyles.miniButtonMid))
                    ShipTuningSession.FlyInHarness(Profile, runAll: true);
                if (GUILayout.Button("Ship Tuning window", EditorStyles.miniButtonRight))
                    ShipTuningWindow.Open();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (m_Ghost == null)
                {
                    if (GUILayout.Button(new GUIContent("Pin ghost", "Freeze the current curves as a faded ghost to compare your next changes against."), EditorStyles.miniButtonLeft))
                        PinGhost("pinned");
                }
                else if (GUILayout.Button($"Clear ghost ({m_GhostLabel})", EditorStyles.miniButtonLeft))
                {
                    m_Ghost = null;
                }

                if (EditorGUILayout.DropdownButton(new GUIContent("Presets"), FocusType.Passive, EditorStyles.miniButtonMid))
                    ShowPresetMenu();
                if (GUILayout.Button(new GUIContent("Duplicate as new ship…", "Save a copy of this profile as the starting point for another ship."), EditorStyles.miniButtonRight))
                {
                    string path = EditorUtility.SaveFilePanelInProject("New ship movement profile", Profile.name + " Copy", "asset", "", "Assets/Data/ShipMovement");
                    ShipMovementProfile copy = ShipTuningSession.SaveCopy(Profile, path);
                    if (copy != null)
                        Selection.activeObject = copy;
                }
            }
        }

        private void PinGhost(string label)
        {
            m_Ghost = ShipProfileAnalysis.Analyze(Profile);
            m_GhostLabel = label;
        }

        private void ShowPresetMenu()
        {
            var menu = new GenericMenu();
            foreach (ShipMovementProfile preset in ShipTuningSession.Presets())
            {
                if (preset == Profile)
                    continue;
                ShipMovementProfile captured = preset;
                menu.AddItem(new GUIContent("Apply/" + preset.name), false, () =>
                {
                    PinGhost("before " + captured.name);
                    ShipTuningSession.ApplyPreset(Profile, captured);
                });
            }

            foreach (ShipMovementProfile other in ShipTuningSession.AllProfiles())
            {
                if (other == Profile)
                    continue;
                ShipMovementProfile captured = other;
                menu.AddItem(new GUIContent("Copy from ship/" + other.name), false, () =>
                {
                    PinGhost("before " + captured.name);
                    ShipTuningSession.ApplyPreset(Profile, captured);
                });
            }

            menu.AddSeparator(string.Empty);
            menu.AddItem(new GUIContent("Save current as preset…"), false, () =>
            {
                ShipMovementProfile copy = ShipTuningSession.SaveCopy(Profile, $"{ShipTuningSession.PresetFolder}/{Profile.name} Preset.asset");
                if (copy != null)
                    EditorGUIUtility.PingObject(copy);
            });
            menu.ShowAsContext();
        }

        // ---- Feel sliders -------------------------------------------------------------------------------

        private void DrawFeelSliders()
        {
            EditorGUILayout.LabelField("Feel", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Each slider moves several stats at once. Fine-tune exact numbers under Raw Stats.", EditorStyles.wordWrappedMiniLabel);

            foreach (ShipFeelMacros.Macro macro in ShipFeelMacros.All)
            {
                float value = macro.Read(Profile);
                Rect row = EditorGUILayout.GetControlRect(false, 30f);
                var labelRect = new Rect(row.x, row.y, EditorGUIUtility.labelWidth, 18f);
                var sliderRect = new Rect(row.x + EditorGUIUtility.labelWidth, row.y, row.width - EditorGUIUtility.labelWidth, 18f);
                var lowRect = new Rect(sliderRect.x, row.y + 15f, sliderRect.width * 0.5f, 14f);
                var highRect = new Rect(sliderRect.x + sliderRect.width * 0.5f, row.y + 15f, sliderRect.width * 0.5f - 52f, 14f);

                EditorGUI.LabelField(labelRect, new GUIContent(macro.Name, macro.Tooltip));
                EditorGUI.BeginChangeCheck();
                float next = GUI.HorizontalSlider(new Rect(sliderRect.x, sliderRect.y + 2f, sliderRect.width - 52f, 14f), value, 0f, 1f);
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(Profile, "Feel: " + macro.Name);
                    macro.Write(Profile, next);
                    EditorUtility.SetDirty(Profile);
                    serializedObject.Update();
                }

                GUI.Label(new Rect(sliderRect.xMax - 46f, sliderRect.y, 46f, 18f), Mathf.RoundToInt(value * 100f) + "%", EditorStyles.miniLabel);
                GUI.Label(lowRect, macro.Low, m_LowStyle);
                GUI.Label(highRect, macro.High, m_HighStyle);
            }
        }

        // ---- Chips --------------------------------------------------------------------------------------

        private readonly struct Chip
        {
            public readonly string Label;
            public readonly ShipScenarioKind Kind;
            public readonly string Id;

            public Chip(string label, ShipScenarioKind kind, string id)
            {
                Label = label;
                Kind = kind;
                Id = id;
            }
        }

        private static readonly Chip[] s_Chips =
        {
            new("To top speed", ShipScenarioKind.Accelerate, ShipFlightMetrics.TimeToTopSpeed),
            new("Stop time", ShipScenarioKind.Stop, ShipFlightMetrics.StopTime),
            new("Stop distance", ShipScenarioKind.Stop, ShipFlightMetrics.StopDistance),
            new("180° turn", ShipScenarioKind.Turn180, ShipFlightMetrics.TurnTime),
            new("Turnaround", ShipScenarioKind.Reversal, ShipFlightMetrics.TurnaroundTime),
            new("Dash extra", ShipScenarioKind.Dash, ShipFlightMetrics.DashExtraDistance),
            new("Boost lasts", ShipScenarioKind.HoldBoost, ShipFlightMetrics.BoostDuration),
            new("Drift carry 1s", ShipScenarioKind.Drift, ShipFlightMetrics.DriftCarry),
            new("Response", ShipScenarioKind.Accelerate, ShipFlightMetrics.ResponseTime),
            new("Carve keeps", ShipScenarioKind.Carve, ShipFlightMetrics.CarveSpeedKept),
            new("Turn-at-speed loss", ShipScenarioKind.TurnAtSpeed, ShipFlightMetrics.TurnSpeedLoss),
            new("Drift swing", ShipScenarioKind.DriftSteer, ShipFlightMetrics.DriftSwingTime),
            new("90° at speed", ShipScenarioKind.TurnAtSpeed, ShipFlightMetrics.TurnAtSpeedTime),
            new("Pivot 180° (rest)", ShipScenarioKind.Turn180, ShipFlightMetrics.TurnTime),
            new("Wall slide (real)", ShipScenarioKind.WallGraze, ShipFlightMetrics.WallSlide),
            new("Wall bounce (real)", ShipScenarioKind.WallGraze, ShipFlightMetrics.WallBounce)
        };

        private void DrawChips()
        {
            EditorGUILayout.LabelField("At a glance (simulated)", EditorStyles.boldLabel);
            const int columns = 4;
            for (int i = 0; i < s_Chips.Length; i += columns)
            {
                Rect row = EditorGUILayout.GetControlRect(false, 38f);
                float width = row.width / columns;
                for (int c = 0; c < columns && i + c < s_Chips.Length; c++)
                    DrawChip(new Rect(row.x + c * width + 1f, row.y, width - 2f, row.height), s_Chips[i + c]);
            }
        }

        private void DrawChip(Rect rect, Chip chip)
        {
            bool has = m_Analysis.TryMetric(chip.Kind, chip.Id, out ShipFlightMetric metric);
            if (!has)
            {
                // World-only scenarios (walls) come from the last real harness run.
                ShipPlaytestReport real = ShipPlaytestReports.Latest(Profile, chip.Kind);
                has = real != null && real.real.TryGet(chip.Id, out metric);
            }
            Color border = !has || !metric.hasTarget ? Superficial35Palette.Charcoal : metric.Passed ? Superficial35Palette.Green : Superficial35Palette.Red;
            EditorGUI.DrawRect(rect, border);
            EditorGUI.DrawRect(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f), Superficial35Palette.Ink);

            string value = has ? metric.Format(metric.value) : "—";
            string delta = string.Empty;
            if (has && m_Ghost != null && m_Ghost.TryMetric(chip.Kind, chip.Id, out ShipFlightMetric ghost) && !float.IsNaN(ghost.value))
            {
                float d = metric.value - ghost.value;
                if (Mathf.Abs(d) > 0.0005f)
                    delta = (d > 0f ? " +" : " ") + d.ToString("0.###");
            }

            string tooltip = has && metric.hasTarget ? $"Target {(metric.higherIsBetter ? "≥" : "≤")} {metric.Format(metric.target)}" : "No target set";
            GUI.Label(new Rect(rect.x + 6f, rect.y + 2f, rect.width - 8f, 14f), new GUIContent(chip.Label, tooltip), m_ChipLabel);
            GUI.Label(new Rect(rect.x + 6f, rect.y + 15f, rect.width - 8f, 20f), new GUIContent(value + delta, tooltip), m_ChipValue);
        }

        // ---- Graphs -------------------------------------------------------------------------------------

        private void DrawGraphs()
        {
            EditorGUILayout.LabelField("Response", EditorStyles.boldLabel);
            Tab = (GraphTab)GUILayout.Toolbar((int)Tab, s_TabNames, EditorStyles.miniButton);

            float width = EditorGUIUtility.currentViewWidth - 40f;
            switch (Tab)
            {
                case GraphTab.Speed:
                    Graph("Accelerate from rest (s → u/s)", ShipScenarioKind.Accelerate, ShipProfileAnalysis.Speed, "s", "",
                        Marker("target", Profile.Targets.timeToTopSpeed, true), Marker("top speed", Profile.topSpeed, false));
                    Graph("Full speed, then let go", ShipScenarioKind.Stop, ShipProfileAnalysis.Speed, "s", "",
                        Marker("release", 1f, true), Marker("stop target", 1f + Profile.Targets.stopTime, true));
                    break;

                case GraphTab.Turning:
                    Graph("Flick aim 180° (heading °)", ShipScenarioKind.Turn180, ShipProfileAnalysis.Heading, "s", "°",
                        Marker("target", Profile.Targets.turn180Time, true), Marker("180°", 180f, false));
                    Graph("Turn rate (°/s)", ShipScenarioKind.Turn180, ShipProfileAnalysis.TurnRate, "s", "",
                        Marker("max", Profile.maxTurnRate, false));
                    break;

                case GraphTab.Strafe:
                    Graph("Strafe sideways (u/s)", ShipScenarioKind.Strafe, ShipProfileAnalysis.Speed, "s", "",
                        Marker("top speed", Profile.topSpeed, false));
                    Graph("Reverse (u/s)", ShipScenarioKind.Reverse, ShipProfileAnalysis.Speed, "s", "",
                        Marker("top speed", Profile.topSpeed, false));
                    Graph("Snap right → left (sideways velocity)", ShipScenarioKind.Reversal, ShipProfileAnalysis.VelocityX, "s", "",
                        Marker("flip", 0.8f, true));
                    break;

                case GraphTab.DashBoost:
                    Graph("Tap dash while cruising (u/s)", ShipScenarioKind.Dash, ShipProfileAnalysis.Speed, "s", "",
                        Marker("tap", 0.6f, true), Marker("dash speed", Profile.dashSpeed, false));
                    Graph("Hold boost (u/s)", ShipScenarioKind.HoldBoost, ShipProfileAnalysis.Speed, "s", "",
                        Marker("boost speed", Profile.topSpeed * Profile.boostSpeedMultiplier, false), Marker("min duration", Profile.Targets.boostDuration, true));
                    Graph("Hold boost: energy (%)", ShipScenarioKind.HoldBoost, ShipProfileAnalysis.Energy, "s", "%");
                    break;

                case GraphTab.Drift:
                    Graph("Flight assist off: thrust, then turn and coast (u/s)", ShipScenarioKind.Drift, ShipProfileAnalysis.Speed, "s", "",
                        Marker("coast", 1.5f, true), Marker("drift cap", Profile.driftMaxSpeed, false));
                    Graph("Drift path (top-down)", ShipScenarioKind.Drift, ShipProfileAnalysis.Path, "", "", equalAspect: true);
                    break;

                case GraphTab.Personality:
                    Graph("Swing the stick 90° at full speed (u/s)", ShipScenarioKind.Carve, ShipProfileAnalysis.Speed, "s", "",
                        Marker("swing", 0.8f, true), Marker("top speed", Profile.topSpeed, false));
                    Graph("Carve path (top-down)", ShipScenarioKind.Carve, ShipProfileAnalysis.Path, "", "", equalAspect: true);
                    Graph("Hard turn at full speed (u/s)", ShipScenarioKind.TurnAtSpeed, ShipProfileAnalysis.Speed, "s", "",
                        Marker("flick", 0.8f, true), Marker("top speed", Profile.topSpeed, false));
                    Graph("Drift: thrust after turning (top-down)", ShipScenarioKind.DriftSteer, ShipProfileAnalysis.Path, "", "", equalAspect: true);
                    break;

                case GraphTab.Paths:
                    Graph("Slalom path (top-down)", ShipScenarioKind.Slalom, ShipProfileAnalysis.Path, "", "", equalAspect: true);
                    Graph("Right → left snap path (top-down)", ShipScenarioKind.Reversal, ShipProfileAnalysis.Path, "", "", equalAspect: true);
                    Graph("Dash path (top-down)", ShipScenarioKind.Dash, ShipProfileAnalysis.Path, "", "", equalAspect: true);
                    break;
            }

            EditorGUILayout.LabelField("Line = prediction · faded = pinned ghost · dots = last real harness flight · hover for values", EditorStyles.centeredGreyMiniLabel);
        }

        private static GraphMarker Marker(string label, float value, bool vertical) =>
            new(label, value, vertical, vertical ? Superficial35Palette.Gold : Superficial35Palette.Violet);

        private void Graph(string title, ShipScenarioKind kind, System.Func<IReadOnlyList<ShipFlightSample>, List<Vector2>> map,
            string xUnit, string yUnit, params GraphMarker[] markers) => Graph(title, kind, map, xUnit, yUnit, false, markers);

        private void Graph(string title, ShipScenarioKind kind, System.Func<IReadOnlyList<ShipFlightSample>, List<Vector2>> map,
            string xUnit, string yUnit, bool equalAspect, params GraphMarker[] markers)
        {
            var series = new List<GraphSeries>(3);
            if (m_Ghost != null)
                series.Add(new GraphSeries("ghost", map(m_Ghost.Samples[kind]), Superficial35Palette.Mauve, 1.5f));
            series.Add(new GraphSeries("prediction", map(m_Analysis.Samples[kind]), Superficial35Palette.Cyan, 2.5f));

            ShipPlaytestReport real = ShipPlaytestReports.Latest(Profile, kind);
            if (real != null && real.realSamples.Count > 0)
                series.Add(new GraphSeries("real", map(real.realSamples), Superficial35Palette.Gold, 2f, dotted: true));

            Rect rect = GUILayoutUtility.GetRect(10f, k_GraphHeight, GUILayout.ExpandWidth(true));
            Rect range = ShipFlightGraph.Bounds(series, new Rect(0f, 0f, 1f, 1f));
            if (!equalAspect)
            {
                range.yMin = Mathf.Min(range.yMin, 0f);
                foreach (GraphMarker marker in markers)
                {
                    if (!marker.Vertical)
                        range.yMax = Mathf.Max(range.yMax, marker.Value * 1.08f);
                }
            }

            ShipFlightGraph.Draw(rect, title, xUnit, yUnit, range, series, markers, equalAspect);
            EditorGUILayout.Space(4f);
        }

        // ---- Raw stats ----------------------------------------------------------------------------------

        private void DrawRawStats()
        {
            bool open = SessionState.GetBool(k_RawKey, true);
            open = EditorGUILayout.BeginFoldoutHeaderGroup(open, "Raw Stats");
            SessionState.SetBool(k_RawKey, open);
            if (open)
            {
                serializedObject.Update();
                DrawPropertiesExcluding(serializedObject, "m_Script");
                serializedObject.ApplyModifiedProperties();
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void EnsureStyles()
        {
            if (m_ChipValue != null)
                return;
            m_ChipLabel = new GUIStyle(EditorStyles.miniLabel) { normal = { textColor = Superficial35Palette.Mist } };
            m_ChipValue = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, normal = { textColor = Superficial35Palette.Ice } };
            m_LowStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleLeft };
            m_HighStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleRight };
        }
    }
}
