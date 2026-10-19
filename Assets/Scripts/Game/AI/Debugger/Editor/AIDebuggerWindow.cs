using System.Collections.Generic;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Debugger.Editor
{
    /// <summary>
    /// Shows what each bot is thinking while the game runs: every option each channel scored, why (each consideration's
    /// input, curve and score), and a timeline of recent decisions. Pause/Step freeze the bots' thinking so a decision
    /// can be read. Selecting a bot's ship selects it here, and its brain graph lights up with live scores.
    /// </summary>
    internal sealed class AIDebuggerWindow : EditorWindow
    {
        private const float TimelineSeconds = 30f;
        private const float RowHeight = 18f;
        private const float RepaintInterval = 0.1f;

        [SerializeField] private BotChannel channel = BotChannel.Movement;
        [SerializeField] private bool followSelection = true;
        [SerializeField] private bool liveGraph = true;

        private BotAgent selected;
        private int expandedOption = -1;
        private Vector2 listScroll;
        private Vector2 detailScroll;
        private double nextRepaint;
        private readonly BrainGraphOverlay overlay = new();
        private readonly List<int> order = new();

        private static readonly string[] ChannelNames = System.Enum.GetNames(typeof(BotChannel));

        [MenuItem("CQC/AI/AI Debugger", priority = 301)]
        [MenuItem("Window/AI/AI Debugger")]
        public static void Open()
        {
            var window = GetWindow<AIDebuggerWindow>();
            window.titleContent = new GUIContent("AI Debugger");
            window.minSize = new Vector2(520, 360);
        }

        private void OnEnable()
        {
            Selection.selectionChanged += OnSelectionChanged;
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void OnDisable()
        {
            Selection.selectionChanged -= OnSelectionChanged;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            overlay.Clear();
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode)
                return;
            selected = null;
            overlay.Clear();
        }

        private void OnSelectionChanged()
        {
            if (!followSelection || Selection.activeGameObject == null)
                return;
            var bot = Selection.activeGameObject.GetComponentInChildren<BotAgent>() ??
                      Selection.activeGameObject.GetComponentInParent<BotAgent>();
            if (bot != null && bot != selected)
                Select(bot, false);
        }

        private void OnEditorUpdate()
        {
            if (!EditorApplication.isPlaying || EditorApplication.timeSinceStartup < nextRepaint)
                return;
            nextRepaint = EditorApplication.timeSinceStartup + RepaintInterval;
            if (selected == null && BotWorld.Current.Bots.Count > 0)
                selected = BotWorld.Current.Bots[0];
            overlay.Update(liveGraph ? selected : null);
            Repaint();
        }

        private void Select(BotAgent bot, bool ping)
        {
            selected = bot;
            expandedOption = -1;
            if (ping && bot != null)
                EditorGUIUtility.PingObject(bot.gameObject);
            Repaint();
        }

        private void OnGUI()
        {
            DrawToolbar();
            if (!EditorApplication.isPlaying) {
                EditorGUILayout.HelpBox("Enter Play Mode with some bots to see what they're thinking.\n" +
                                        "Tip: the Start Level toolbar has Bots and Bot Difficulty options.", MessageType.Info);
                return;
            }

            using (new EditorGUILayout.HorizontalScope()) {
                DrawBotList();
                using (new EditorGUILayout.VerticalScope()) {
                    if (selected == null || selected.Mind == null || selected.Brain == null) {
                        EditorGUILayout.HelpBox("No bot selected.", MessageType.None);
                    } else {
                        DrawChannel();
                        DrawTimeline();
                    }
                }
            }
        }

        private void DrawToolbar()
        {
            using var _ = new EditorGUILayout.HorizontalScope(EditorStyles.toolbar);
            var director = BotDirector.HasInstance ? BotDirector.Instance : null;
            using (new EditorGUI.DisabledScope(director == null)) {
                bool paused = director != null && director.Paused;
                bool pause = GUILayout.Toggle(paused, new GUIContent("Pause Bots", "Freezes every bot's thinking and flying."), EditorStyles.toolbarButton);
                if (director != null && pause != paused)
                    director.Paused = pause;
                using (new EditorGUI.DisabledScope(!paused)) {
                    if (GUILayout.Button(new GUIContent("Step", "Runs the bots for one physics step."), EditorStyles.toolbarButton))
                        director.StepOnce();
                }
            }
            GUILayout.Space(8);
            followSelection = GUILayout.Toggle(followSelection, new GUIContent("Follow Selection", "Selecting a bot's ship shows it here."), EditorStyles.toolbarButton);
            liveGraph = GUILayout.Toggle(liveGraph, new GUIContent("Live Graph", "Shows this bot's scores on its open brain graph."), EditorStyles.toolbarButton);
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(selected == null || selected.Brain == null)) {
                if (GUILayout.Button("Open Brain", EditorStyles.toolbarButton))
                    AssetDatabase.OpenAsset(selected.Brain);
            }
        }

        private void DrawBotList()
        {
            using var scroll = new EditorGUILayout.ScrollViewScope(listScroll, GUILayout.Width(170));
            listScroll = scroll.scrollPosition;
            var bots = BotWorld.Current.Bots;
            if (bots.Count == 0)
                GUILayout.Label("No bots.", EditorStyles.miniLabel);
            foreach (var bot in bots) {
                if (bot == null)
                    continue;
                var style = bot == selected ? EditorStyles.boldLabel : EditorStyles.label;
                if (GUILayout.Button(bot.DisplayName, style))
                    Select(bot, true);
                if (bot.Mind == null || bot.Brain == null)
                    continue;
                var move = bot.Mind.GetChannel(BotChannel.Movement);
                var weapons = bot.Mind.GetChannel(BotChannel.Weapons);
                GUILayout.Label($"  {ActionName(bot, move.Current)} · {ActionName(bot, weapons.Current)}", EditorStyles.miniLabel);
            }
        }

        private void DrawChannel()
        {
            int newChannel = GUILayout.Toolbar((int)channel, ChannelNames);
            if (newChannel != (int)channel) {
                channel = (BotChannel)newChannel;
                expandedOption = -1;
            }

            var state = selected.Mind.GetChannel(channel);
            var trace = state.Trace;
            float now = BotWorld.Current.Time;
            GUILayout.Label($"Doing: {ActionName(selected, state.Current)}{TargetSuffix(state.Target)} for {now - state.StartTime:0.0}s · " +
                            $"decided {now - trace.Time:0.00}s ago", EditorStyles.miniBoldLabel);
            if (!selected.Mind.TraceEnabled)
                EditorGUILayout.HelpBox("Tracing is off for this bot.", MessageType.None);

            float best = 0f;
            for (int i = 0; i < trace.OptionCount; i++)
                best = Mathf.Max(best, trace.GetOption(i).Score);

            order.Clear();
            for (int i = 0; i < trace.OptionCount; i++)
                order.Add(i);
            order.Sort((a, b) => trace.GetOption(b).Score.CompareTo(trace.GetOption(a).Score));

            using var scroll = new EditorGUILayout.ScrollViewScope(detailScroll, GUILayout.ExpandHeight(true));
            detailScroll = scroll.scrollPosition;
            if (trace.OptionCount == 0)
                GUILayout.Label("No options scored yet.", EditorStyles.miniLabel);
            foreach (int i in order) {
                ref readonly var option = ref trace.GetOption(i);
                var rect = GUILayoutUtility.GetRect(0, RowHeight, GUILayout.ExpandWidth(true));
                bool chosen = i == trace.Chosen;
                DrawBar(rect, best > 0f ? option.Score / best : 0f, AIDebugColors.ForChannel(channel), chosen);
                string label = $"{(chosen ? "▶ " : "")}{ActionName(selected, option.Action)}{TargetSuffix(option.Target)}" +
                               $"   {option.Score:0.000}{(option.Momentum ? "  (momentum)" : "")}";
                if (GUI.Button(rect, label, chosen ? EditorStyles.boldLabel : EditorStyles.label))
                    expandedOption = expandedOption == i ? -1 : i;
                if (expandedOption == i)
                    DrawConsiderations(trace, option);
            }
        }

        private void DrawConsiderations(ChannelTrace trace, in ChannelTrace.Option option)
        {
            var brain = selected.Brain;
            GUILayout.Label($"    Weight {option.Weight:0.00}", EditorStyles.miniLabel);
            if (option.ConsiderationCount == 0)
                GUILayout.Label("    No considerations: always scores its weight.", EditorStyles.miniLabel);
            for (int c = 0; c < option.ConsiderationCount; c++) {
                ref readonly var value = ref trace.GetConsideration(option.FirstConsideration + c);
                var entry = brain.Considerations[value.Consideration];
                var row = GUILayoutUtility.GetRect(0, 34f, GUILayout.ExpandWidth(true));
                row.xMin += 16f;
                var curveRect = new Rect(row.x, row.y + 1f, 48f, 32f);
                DrawCurve(curveRect, brain, entry.Curve, value.Input, value.Skipped);
                var barRect = new Rect(curveRect.xMax + 6f, row.y + 8f, row.width - curveRect.width - 6f, RowHeight);
                DrawBar(barRect, value.Skipped ? 0f : value.Score, Superficial35Palette.Teal, false);
                string text = value.Skipped
                    ? $"{entry.Name}: skipped (an earlier consideration was 0)"
                    : $"{entry.Name}: input {value.Input:0.00} → score {value.Score:0.00}";
                GUI.Label(barRect, text, EditorStyles.miniLabel);
            }
        }

        private void DrawTimeline()
        {
            GUILayout.Label($"Last {TimelineSeconds:0}s of decisions", EditorStyles.miniBoldLabel);
            var area = GUILayoutUtility.GetRect(0, ChannelNames.Length * RowHeight + 4f, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(area, Superficial35Palette.Ink);
            var history = selected.Mind.History;
            float now = BotWorld.Current.Time;
            float start = now - TimelineSeconds;
            float X(float t) => area.x + (t - start) / TimelineSeconds * area.width;

            for (int ch = 0; ch < ChannelNames.Length; ch++) {
                var lane = new Rect(area.x, area.y + 2f + ch * RowHeight, area.width, RowHeight - 2f);
                var color = AIDebugColors.ForChannel((BotChannel)ch);
                int previousAction = int.MinValue;
                for (int e = 0; e < history.Count; e++) {
                    ref readonly var decision = ref history[e];
                    if ((int)decision.Channel != ch)
                        continue;
                    // A new target for the same action continues the same block.
                    if (decision.Action == previousAction)
                        continue;
                    previousAction = decision.Action;
                    float end = now;
                    for (int n = e + 1; n < history.Count; n++) {
                        if (history[n].Channel == decision.Channel && history[n].Action != decision.Action) {
                            end = history[n].Time;
                            break;
                        }
                    }
                    if (end < start || decision.Action < 0)
                        continue;
                    float x0 = Mathf.Max(lane.x, X(decision.Time));
                    var segment = new Rect(x0, lane.y, Mathf.Max(1f, X(end) - x0), lane.height);
                    float shade = 0.45f + 0.55f * Mathf.Repeat(decision.Action * 0.37f, 1f);
                    EditorGUI.DrawRect(segment, AIDebugColors.WithAlpha(color, shade));
                    var content = new GUIContent(segment.width > 40f ? ActionName(selected, decision.Action) : string.Empty,
                        $"{ActionName(selected, decision.Action)}{TargetSuffix(decision.Target)} · score {decision.Score:0.00} · at {decision.Time:0.0}s");
                    GUI.Label(segment, content, EditorStyles.miniLabel);
                }
            }
        }

        private static void DrawBar(Rect rect, float fill, Color color, bool highlight)
        {
            EditorGUI.DrawRect(rect, AIDebugColors.WithAlpha(Superficial35Palette.Charcoal, 0.5f));
            var filled = rect;
            filled.width *= Mathf.Clamp01(fill);
            EditorGUI.DrawRect(filled, AIDebugColors.WithAlpha(color, highlight ? 0.85f : 0.45f));
        }

        private static void DrawCurve(Rect rect, BotBrain brain, int curve, float input, bool skipped)
        {
            EditorGUI.DrawRect(rect, Superficial35Palette.Ink);
            if (Event.current.type != EventType.Repaint)
                return;
            Handles.color = Superficial35Palette.Gold;
            var previous = Vector3.zero;
            const int samples = 24;
            for (int i = 0; i <= samples; i++) {
                float x = i / (float)samples;
                float y = Mathf.Clamp01(brain.EvaluateCurve(curve, x));
                var point = new Vector3(rect.x + x * rect.width, rect.yMax - y * rect.height);
                if (i > 0)
                    Handles.DrawLine(previous, point);
                previous = point;
            }
            if (skipped)
                return;
            float mx = rect.x + Mathf.Clamp01(input) * rect.width;
            EditorGUI.DrawRect(new Rect(mx - 0.5f, rect.y, 1f, rect.height), Superficial35Palette.Mint);
        }

        private static string ActionName(BotAgent bot, int action) =>
            action >= 0 && action < bot.Brain.Actions.Count ? bot.Brain.Actions[action].Name : "Nothing";

        private static string TargetSuffix(in BotTarget target)
        {
            if (target.IsShip) {
                var agent = BotWorld.Current.GetAgentComponent(target.AgentId);
                return $" → {(agent != null ? agent.DisplayName : $"#{target.AgentId}")}";
            }
            return target.IsPoint ? $" → {target.Point.name}" : string.Empty;
        }
    }
}
