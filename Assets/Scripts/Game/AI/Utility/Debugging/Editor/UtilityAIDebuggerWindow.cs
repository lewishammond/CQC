using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CQC.Game.UI.Palette;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.AI.Utility.Scoring;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace CQC.Game.AI.Utility.Debugging.Editor
{
    /// <summary>
    /// Connects to a live <see cref="UtilityAgent"/> and shows, per brain, how it is deciding now (score bars and the
    /// full input breakdown) and what it decided over time (scrubbable timeline). Requires CQC_DEBUG_AI_DECISIONS.
    /// </summary>
    public sealed class UtilityAIDebuggerWindow : EditorWindow
    {
        public const string MenuPath = "Window/CQC/AI/Utility AI Debugger";

        [SerializeField] private string agentName;
        [SerializeField] private bool followSelection = true;
        [SerializeField] private int historyLength = UtilityDecisionRecorder.DefaultCapacity;
        [SerializeField] private bool showOnGraph = true;

        private UtilityAgent m_Agent;
        private UtilityDecisionRecorder m_Recorder;
        private bool m_Paused;
        private float m_SelectedTime = float.PositiveInfinity;

        private PopupField<UtilityAgent> m_AgentPopup;
        private Toggle m_PauseToggle;
        private Label m_Status;
        private VisualElement m_Columns;
        private readonly List<BrainColumn> m_BrainColumns = new();
        private readonly StringBuilder m_Text = new();
        private readonly UtilityGraphLiveView m_LiveView = new();

        [MenuItem(MenuPath)]
        public static void Open() => GetWindow<UtilityAIDebuggerWindow>("Utility AI Debugger");

        private void OnEnable()
        {
            UtilityAgent.BrainSetCreated += OnBrainSetCreated;
            Selection.selectionChanged += OnSelectionChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void OnDisable()
        {
            UtilityAgent.BrainSetCreated -= OnBrainSetCreated;
            Selection.selectionChanged -= OnSelectionChanged;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Disconnect();
        }

        private void CreateGUI()
        {
            rootVisualElement.style.backgroundColor = Superficial35Palette.Black;
            rootVisualElement.style.color = Superficial35Palette.Ice;

            var toolbar = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, paddingBottom = 4, paddingTop = 4 } };
            m_AgentPopup = new PopupField<UtilityAgent>("Agent", new List<UtilityAgent>(), 0,
                a => a != null ? a.name : "(none)", a => a != null ? a.name : "(none)");
            m_AgentPopup.style.minWidth = 260;
            m_AgentPopup.RegisterValueChangedCallback(e => Connect(e.newValue));
            toolbar.Add(m_AgentPopup);

            var follow = new Toggle("Follow Selection") { value = followSelection };
            follow.RegisterValueChangedCallback(e => followSelection = e.newValue);
            toolbar.Add(follow);

            m_PauseToggle = new Toggle("Paused") { tooltip = "Freezes the view; the game keeps running." };
            m_PauseToggle.RegisterValueChangedCallback(e =>
            {
                m_Paused = e.newValue;
                if (!m_Paused)
                    m_SelectedTime = float.PositiveInfinity;
            });
            toolbar.Add(m_PauseToggle);

            var onGraph = new Toggle("Show on Graph")
            {
                value = showOnGraph,
                tooltip = "Draws live scores on the agent's graph while it is open: numbers on ports, fill bars, winner wires."
            };
            onGraph.RegisterValueChangedCallback(e =>
            {
                showOnGraph = e.newValue;
                if (showOnGraph)
                    m_LiveView.Show(m_Agent);
                else
                    m_LiveView.Clear();
            });
            toolbar.Add(onGraph);

            toolbar.Add(new Button(() => StepChange(-1)) { text = "◀ Change", tooltip = "Previous decision change" });
            toolbar.Add(new Button(() => StepChange(1)) { text = "Change ▶", tooltip = "Next decision change" });
            toolbar.Add(new Button(() => m_Recorder?.Clear()) { text = "Clear" });

            var length = new IntegerField("History") { value = historyLength, isDelayed = true, tooltip = "Evaluations kept per brain." };
            length.style.width = 140;
            length.RegisterValueChangedCallback(e =>
            {
                historyLength = Mathf.Clamp(e.newValue, 10, 100000);
                Connect(m_Agent);
            });
            toolbar.Add(length);

            toolbar.Add(new Button(ExportCsv) { text = "Export CSV" });
            toolbar.Add(new Button(OpenGraph) { text = "Open Graph" });
            rootVisualElement.Add(toolbar);

            m_Status = new Label { style = { color = Superficial35Palette.Mist, marginLeft = 4 } };
            rootVisualElement.Add(m_Status);

            var scroll = new ScrollView(ScrollViewMode.Horizontal) { style = { flexGrow = 1 } };
            m_Columns = new VisualElement { style = { flexDirection = FlexDirection.Row, flexGrow = 1 } };
            scroll.Add(m_Columns);
            rootVisualElement.Add(scroll);

            rootVisualElement.schedule.Execute(Refresh).Every(100);
            TryReconnect();
        }

        private void TryReconnect()
        {
            if (m_Agent != null)
                return;
            foreach (UtilityAgent agent in UtilityAgent.Active)
            {
                if (agent != null && agent.name == agentName)
                {
                    Connect(agent);
                    return;
                }
            }
        }

        private void OnSelectionChanged()
        {
            if (!followSelection || Selection.activeGameObject == null)
                return;
            var agent = Selection.activeGameObject.GetComponentInParent<UtilityAgent>();
            if (agent != null && agent != m_Agent)
                Connect(agent);
        }

        private void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode)
                Disconnect();
        }

        private void OnBrainSetCreated(UtilityAgent agent)
        {
            if (agent == m_Agent)
                Connect(agent);
        }

        private void Connect(UtilityAgent agent)
        {
            Disconnect();
            m_Agent = agent;
            if (agent == null)
                return;

            agentName = agent.name;
            if (agent.BrainSet != null)
            {
                m_Recorder = new UtilityDecisionRecorder(agent.BrainSet, historyLength);
                m_Recorder.Attach();
            }
            m_SelectedTime = float.PositiveInfinity;
            BuildColumns();
            if (showOnGraph)
                m_LiveView.Show(agent);
        }

        private void Disconnect()
        {
            m_Recorder?.Detach();
            m_Recorder = null;
            m_LiveView.Clear();
            m_Agent = null;
            m_BrainColumns.Clear();
            m_Columns?.Clear();
        }

        private void BuildColumns()
        {
            m_BrainColumns.Clear();
            m_Columns?.Clear();
            if (m_Recorder == null || m_Columns == null)
                return;

            foreach (BrainHistory history in m_Recorder.Histories)
            {
                var column = new BrainColumn(this, history);
                m_BrainColumns.Add(column);
                m_Columns.Add(column.Root);
            }
        }

        private void Refresh()
        {
            RefreshAgentList();

            if (m_Agent == null)
            {
                m_Status.text = Application.isPlaying
                    ? "Pick an agent (or select a GameObject with a UtilityAgent)."
                    : "Enter Play Mode to debug live agents.";
                return;
            }

            if (m_Recorder == null && m_Agent.BrainSet != null)
                Connect(m_Agent);

            m_Status.text = m_Paused
                ? $"{m_Agent.name} — paused at {m_SelectedTime:0.00}s"
                : $"{m_Agent.name} — live";
            foreach (BrainColumn column in m_BrainColumns)
                column.Refresh(m_Paused ? m_SelectedTime : float.PositiveInfinity);
            if (showOnGraph && !m_Paused)
                m_LiveView.Refresh();
        }

        private void RefreshAgentList()
        {
            var agents = new List<UtilityAgent> { null };
            foreach (UtilityAgent agent in UtilityAgent.Active)
            {
                if (agent != null)
                    agents.Add(agent);
            }
            m_AgentPopup.choices = agents;
            m_AgentPopup.SetValueWithoutNotify(agents.Contains(m_Agent) ? m_Agent : null);
        }

        internal void Select(float time)
        {
            m_SelectedTime = time;
            m_Paused = true;
            m_PauseToggle.SetValueWithoutNotify(true);
            Refresh();
        }

        private void StepChange(int direction)
        {
            if (m_Recorder == null)
                return;

            float current = float.IsPositiveInfinity(m_SelectedTime) ? float.MaxValue : m_SelectedTime;
            float best = direction < 0 ? float.NegativeInfinity : float.PositiveInfinity;
            foreach (BrainHistory history in m_Recorder.Histories)
            {
                for (int i = 0; i < history.Count; i++)
                {
                    if (!history.Changed(i))
                        continue;
                    float t = history.Time(i);
                    if (direction < 0 && t < current && t > best)
                        best = t;
                    if (direction > 0 && t > current && t < best)
                        best = t;
                }
            }

            if (!float.IsInfinity(best))
                Select(best);
        }

        private void ExportCsv()
        {
            if (m_Recorder == null)
                return;

            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "UtilityAI");
            Directory.CreateDirectory(folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            foreach (BrainHistory history in m_Recorder.Histories)
            {
                var csv = new StringBuilder("time,frame,winner,changed");
                for (int o = 0; o < history.OptionCount; o++)
                    csv.Append(',').Append(history.Brain.GetOptionName(o).Replace(',', ' '));
                csv.AppendLine();
                for (int i = 0; i < history.Count; i++)
                {
                    csv.Append(history.Time(i).ToString("0.###")).Append(',').Append(history.Frame(i)).Append(',')
                        .Append(history.Brain.GetOptionName(history.Winner(i)).Replace(',', ' ')).Append(',')
                        .Append(history.Changed(i) ? 1 : 0);
                    for (int o = 0; o < history.OptionCount; o++)
                        csv.Append(',').Append(history.FinalScore(i, o).ToString("0.####"));
                    csv.AppendLine();
                }
                string file = Path.Combine(folder, $"{m_Agent.name}_{history.Brain.Name}_{stamp}.csv");
                File.WriteAllText(file, csv.ToString());
            }
            EditorUtility.RevealInFinder(folder);
        }

        private void OpenGraph()
        {
            if (m_Agent != null && m_Agent.Graph != null)
                AssetDatabase.OpenAsset(m_Agent.Graph);
        }

        internal static Color OptionColor(int option)
        {
            switch (option < 0 ? -1 : option % 10)
            {
                case 0: return Superficial35Palette.Cyan;
                case 1: return Superficial35Palette.Gold;
                case 2: return Superficial35Palette.Magenta;
                case 3: return Superficial35Palette.Green;
                case 4: return Superficial35Palette.Orange;
                case 5: return Superficial35Palette.Petal;
                case 6: return Superficial35Palette.Mint;
                case 7: return Superficial35Palette.Red;
                case 8: return Superficial35Palette.Lime;
                case 9: return Superficial35Palette.Blue;
                default: return Superficial35Palette.Charcoal;
            }
        }

        /// <summary>Explains entry <paramref name="index"/>: winner, margin, then every option's scores and inputs.</summary>
        internal string Explain(BrainHistory history, int index)
        {
            m_Text.Clear();
            int winner = history.Winner(index);
            int runnerUp = history.RunnerUp(index);
            m_Text.Append(history.Time(index).ToString("0.00")).Append("s  frame ").Append(history.Frame(index)).AppendLine();
            if (winner >= 0)
            {
                m_Text.Append(history.Brain.GetOptionName(winner)).Append(" won");
                if (runnerUp >= 0)
                {
                    float margin = history.FinalScore(index, winner) - history.FinalScore(index, runnerUp);
                    m_Text.Append(", beat ").Append(history.Brain.GetOptionName(runnerUp)).Append(" by ")
                        .Append(margin.ToString("0.###"));
                }
                m_Text.AppendLine();
            }
            else
            {
                m_Text.AppendLine("No option reached the minimum score.");
            }

            for (int o = 0; o < history.OptionCount; o++)
            {
                m_Text.AppendLine();
                m_Text.Append(o == winner ? "▶ " : "   ").Append(history.Brain.GetOptionName(o)).Append("  ")
                    .Append(history.FinalScore(index, o).ToString("0.###"));
                if (history.MomentumApplied(index, o))
                    m_Text.Append("  (+momentum)");
                m_Text.AppendLine();

                int utility = history.Brain.Definition.Options[o];
                int failed = history.FailedPrecondition(index, o);
                if (failed >= 0)
                {
                    m_Text.Append("      ✗ requires ").Append(history.Brain.GetRequirementName(utility, failed)).AppendLine(" failed");
                    continue;
                }

                ReadOnlySpan<InputTrace> inputs = history.Inputs(index, o);
                for (int i = 0; i < inputs.Length; i++)
                {
                    m_Text.Append("      ").Append(history.Brain.GetInputName(utility, i)).Append(": ")
                        .Append(inputs[i].Raw.ToString("0.###")).Append(" → ").AppendLine(inputs[i].Score.ToString("0.###"));
                }
            }
            return m_Text.ToString();
        }

        /// <summary>One-line reason for a decision change, naming the winner input that moved most.</summary>
        internal string DescribeChange(BrainHistory history, int index)
        {
            int winner = history.Winner(index);
            string text = $"{history.Time(index):0.00}s: {history.Brain.GetOptionName(winner)}";
            int runnerUp = history.RunnerUp(index);
            if (winner >= 0 && runnerUp >= 0)
                text += $" beat {history.Brain.GetOptionName(runnerUp)} by " +
                        $"{history.FinalScore(index, winner) - history.FinalScore(index, runnerUp):0.###}";
            if (winner < 0 || index == 0)
                return text;

            ReadOnlySpan<InputTrace> now = history.Inputs(index, winner);
            ReadOnlySpan<InputTrace> before = history.Inputs(index - 1, winner);
            int moved = -1;
            float delta = 0f;
            for (int i = 0; i < now.Length && i < before.Length; i++)
            {
                float d = Mathf.Abs(now[i].Score - before[i].Score);
                if (d > delta)
                {
                    delta = d;
                    moved = i;
                }
            }
            if (moved < 0)
                return text;

            string label = history.Brain.GetInputName(history.Brain.Definition.Options[winner], moved);
            return $"{text}: {label} {before[moved].Score:0.##} → {now[moved].Score:0.##}";
        }

        /// <summary>Latest entry at or before <paramref name="time"/>, or -1.</summary>
        internal static int IndexAt(BrainHistory history, float time)
        {
            for (int i = history.Count - 1; i >= 0; i--)
            {
                if (history.Time(i) <= time)
                    return i;
            }
            return -1;
        }

        private sealed class BrainColumn
        {
            private readonly UtilityAIDebuggerWindow m_Window;
            private readonly BrainHistory m_History;
            private readonly Label m_Header;
            private readonly VisualElement m_Bars;
            private readonly Label m_Breakdown;
            private readonly TimelineElement m_Timeline;
            private readonly List<(VisualElement fill, Label label)> m_BarElements = new();

            public BrainColumn(UtilityAIDebuggerWindow window, BrainHistory history)
            {
                m_Window = window;
                m_History = history;

                Root = new VisualElement
                {
                    style =
                    {
                        width = 380, marginRight = 6, paddingLeft = 6, paddingRight = 6, paddingTop = 6,
                        backgroundColor = Superficial35Palette.Ink,
                    },
                };

                m_Header = new Label { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 14 } };
                Root.Add(m_Header);

                m_Timeline = new TimelineElement(window, history);
                Root.Add(m_Timeline);

                m_Bars = new VisualElement { style = { marginTop = 6 } };
                for (int o = 0; o < history.OptionCount; o++)
                {
                    var row = new VisualElement { style = { height = 18, marginBottom = 2, backgroundColor = Superficial35Palette.Plum } };
                    var fill = new VisualElement { style = { position = Position.Absolute, left = 0, top = 0, bottom = 0, backgroundColor = OptionColor(o) } };
                    var label = new Label { style = { position = Position.Absolute, left = 4, top = 1, color = Superficial35Palette.Ice } };
                    row.Add(fill);
                    row.Add(label);
                    m_Bars.Add(row);
                    m_BarElements.Add((fill, label));
                }
                Root.Add(m_Bars);

                var foldout = new Foldout { text = "Why", value = true };
                m_Breakdown = new Label { style = { whiteSpace = WhiteSpace.Normal, color = Superficial35Palette.Ice } };
                foldout.Add(m_Breakdown);
                Root.Add(foldout);
            }

            public VisualElement Root { get; }

            public void Refresh(float time)
            {
                int index = IndexAt(m_History, time);
                m_Timeline.SelectedIndex = index;
                m_Timeline.MarkDirtyRepaint();

                if (index < 0)
                {
                    m_Header.text = $"{m_History.Brain.Name}: waiting for an evaluation…";
                    m_Breakdown.text = string.Empty;
                    return;
                }

                int winner = m_History.Winner(index);
                UtilityActionId action = m_History.Brain.GetOptionAction(winner);
                m_Header.text = action != null
                    ? $"{m_History.Brain.Name}: {m_History.Brain.GetOptionName(winner)} → {action.name}"
                    : $"{m_History.Brain.Name}: {m_History.Brain.GetOptionName(winner)}";

                float max = 1f;
                for (int o = 0; o < m_History.OptionCount; o++)
                    max = Mathf.Max(max, m_History.FinalScore(index, o));
                for (int o = 0; o < m_BarElements.Count; o++)
                {
                    float score = m_History.FinalScore(index, o);
                    var (fill, label) = m_BarElements[o];
                    fill.style.width = Length.Percent(Mathf.Clamp01(score / max) * 100f);
                    fill.style.opacity = o == winner ? 1f : 0.45f;
                    label.text = $"{(o == winner ? "▶ " : string.Empty)}{m_History.Brain.GetOptionName(o)}  {score:0.###}";
                }

                m_Breakdown.text = m_Window.Explain(m_History, index);
            }
        }

        /// <summary>Winner bands over time with per-option score lines underneath. Click to scrub.</summary>
        private sealed class TimelineElement : VisualElement
        {
            private const float BandHeight = 10f;

            private readonly UtilityAIDebuggerWindow m_Window;
            private readonly BrainHistory m_History;

            public TimelineElement(UtilityAIDebuggerWindow window, BrainHistory history)
            {
                m_Window = window;
                m_History = history;
                style.height = 90;
                style.marginTop = 4;
                style.backgroundColor = Superficial35Palette.Black;
                generateVisualContent += Draw;
                RegisterCallback<PointerDownEvent>(e => Scrub(e.localPosition.x));
                RegisterCallback<PointerMoveEvent>(e =>
                {
                    if ((e.pressedButtons & 1) != 0)
                        Scrub(e.localPosition.x);
                    UpdateTooltip(e.localPosition.x);
                });
            }

            public int SelectedIndex { get; set; } = -1;

            private bool TryRange(out float start, out float end)
            {
                start = end = 0f;
                if (m_History.Count < 2)
                    return false;
                start = m_History.Time(0);
                end = m_History.Time(m_History.Count - 1);
                return end > start;
            }

            private float X(float time, float start, float end) => (time - start) / (end - start) * contentRect.width;

            private float TimeAt(float x, float start, float end) => start + Mathf.Clamp01(x / contentRect.width) * (end - start);

            private void Scrub(float x)
            {
                if (TryRange(out float start, out float end))
                    m_Window.Select(TimeAt(x, start, end));
            }

            private void UpdateTooltip(float x)
            {
                tooltip = null;
                if (!TryRange(out float start, out float end))
                    return;
                for (int i = 0; i < m_History.Count; i++)
                {
                    if (m_History.Changed(i) && Mathf.Abs(X(m_History.Time(i), start, end) - x) <= 4f)
                    {
                        tooltip = m_Window.DescribeChange(m_History, i);
                        return;
                    }
                }
            }

            private void Draw(MeshGenerationContext context)
            {
                if (!TryRange(out float start, out float end))
                    return;

                Painter2D painter = context.painter2D;
                float width = contentRect.width;
                float height = contentRect.height;
                float plotTop = BandHeight + 4f;
                float plotHeight = height - plotTop - 2f;

                for (int i = 0; i < m_History.Count; i++)
                {
                    float x0 = X(m_History.Time(i), start, end);
                    float x1 = i + 1 < m_History.Count ? X(m_History.Time(i + 1), start, end) : width;
                    painter.fillColor = OptionColor(m_History.Winner(i));
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(x0, 0f));
                    painter.LineTo(new Vector2(Mathf.Max(x1, x0 + 1f), 0f));
                    painter.LineTo(new Vector2(Mathf.Max(x1, x0 + 1f), BandHeight));
                    painter.LineTo(new Vector2(x0, BandHeight));
                    painter.ClosePath();
                    painter.Fill();
                }

                float max = 1f;
                for (int i = 0; i < m_History.Count; i++)
                    for (int o = 0; o < m_History.OptionCount; o++)
                        max = Mathf.Max(max, m_History.FinalScore(i, o));

                painter.lineWidth = 1.5f;
                for (int o = 0; o < m_History.OptionCount; o++)
                {
                    painter.strokeColor = OptionColor(o);
                    painter.BeginPath();
                    for (int i = 0; i < m_History.Count; i++)
                    {
                        var point = new Vector2(X(m_History.Time(i), start, end),
                            plotTop + plotHeight * (1f - Mathf.Clamp01(m_History.FinalScore(i, o) / max)));
                        if (i == 0)
                            painter.MoveTo(point);
                        else
                            painter.LineTo(point);
                    }
                    painter.Stroke();
                }

                painter.strokeColor = Superficial35Palette.Ice;
                painter.lineWidth = 1f;
                for (int i = 0; i < m_History.Count; i++)
                {
                    if (!m_History.Changed(i))
                        continue;
                    float x = X(m_History.Time(i), start, end);
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(x, BandHeight));
                    painter.LineTo(new Vector2(x, BandHeight + 4f));
                    painter.Stroke();
                }

                if (SelectedIndex >= 0 && SelectedIndex < m_History.Count)
                {
                    float x = X(m_History.Time(SelectedIndex), start, end);
                    painter.strokeColor = Superficial35Palette.White;
                    painter.lineWidth = 1.5f;
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(x, 0f));
                    painter.LineTo(new Vector2(x, height));
                    painter.Stroke();
                }
            }
        }
    }
}
