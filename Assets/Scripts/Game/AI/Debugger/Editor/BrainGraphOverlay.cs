using System.Collections.Generic;
using CQC.Game.AI.Editor;
using Unity.GraphToolkit.Editor;
using Unity.GraphToolkit.Editor.GraphVisualization;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Debugger.Editor
{
    /// <summary>
    /// Paints one bot's live scores onto its brain graph while the graph is open: each action fills by how close it is
    /// to winning its channel, each consideration by its score, and its Value port shows "input → score". Curve
    /// previews get a marker at the current input.
    /// </summary>
    internal sealed class BrainGraphOverlay
    {
        private readonly Dictionary<string, INode> nodesById = new();
        private readonly Dictionary<string, float> liveInputs = new();
        private readonly Dictionary<int, float> bestByAction = new();
        private BotBrain brain;
        private Graph graph;
        private Context context;

        public void Update(BotAgent bot)
        {
            if (bot == null || bot.Brain == null || bot.Mind == null) {
                Clear();
                return;
            }
            if (bot.Brain != brain && !Bind(bot.Brain))
                return;
            if (context == null || !context.IsValid) {
                context = Registry.GetActiveContext(graph.ID) ?? Registry.CreateVisualizationContext(graph.ID);
                if (context == null)
                    return;
            }
            if (!context.IsGraphLoaded)
                return;
            context.NodeCustomizationEnabled = true;
            context.PortPreviewEnabled = true;

            liveInputs.Clear();
            for (int ch = 0; ch < (int)BotChannel.Abilities + 1; ch++)
                Paint(bot.Mind.GetChannel((BotChannel)ch).Trace);
            CurvePreview.LiveInput = id => liveInputs.TryGetValue(id, out float value) ? value : null;
        }

        public void Clear()
        {
            if (context != null && context.IsValid)
                context.ClearAllVisualization();
            context = null;
            graph = null;
            brain = null;
            nodesById.Clear();
            liveInputs.Clear();
            CurvePreview.LiveInput = null;
        }

        private bool Bind(BotBrain newBrain)
        {
            Clear();
            string path = AssetDatabase.GetAssetPath(newBrain);
            if (string.IsNullOrEmpty(path))
                return false;
            graph = GraphDatabase.LoadGraph<BotBrainGraph>(path);
            if (graph == null)
                return false;
            brain = newBrain;
            foreach (var node in graph.GetNodes()) {
                nodesById[node.ID.ToString()] = node;
                if (node is ContextNode actionNode) {
                    foreach (var block in actionNode.BlockNodes)
                        nodesById[block.ID.ToString()] = block;
                }
            }
            return true;
        }

        private void Paint(ChannelTrace trace)
        {
            // The winner of the channel fills completely; everything else in proportion to its best option.
            float best = 0f;
            bestByAction.Clear();
            for (int i = 0; i < trace.OptionCount; i++) {
                ref readonly var option = ref trace.GetOption(i);
                best = Mathf.Max(best, option.Score);
                if (!bestByAction.TryGetValue(option.Action, out float score) || option.Score > score)
                    bestByAction[option.Action] = option.Score;
            }

            for (int i = 0; i < trace.OptionCount; i++) {
                ref readonly var option = ref trace.GetOption(i);
                if (bestByAction[option.Action] > option.Score)
                    continue; // Only the best target of each action is shown.
                var action = brain.Actions[option.Action];
                if (TryNode(action.NodeId, out var actionNode))
                    context.GetNodeReference(actionNode.ID).FillAmount = best > 0f ? option.Score / best : 0f;

                for (int c = 0; c < option.ConsiderationCount; c++) {
                    ref readonly var value = ref trace.GetConsideration(option.FirstConsideration + c);
                    var entry = brain.Considerations[value.Consideration];
                    if (!TryNode(entry.NodeId, out var considerationNode))
                        continue;
                    context.GetNodeReference(considerationNode.ID).FillAmount = value.Skipped ? 0f : value.Score;
                    liveInputs[entry.NodeId] = value.Input;
                    var port = considerationNode.GetInputPortByName(ConsiderationNode.ValuePort);
                    if (port != null)
                        context.GetPortReference(port.ID).SetPreview(value.Skipped ? "skipped" : $"{value.Input:0.00} → {value.Score:0.00}");
                }
            }
        }

        private bool TryNode(string id, out INode node)
        {
            node = null;
            return !string.IsNullOrEmpty(id) && nodesById.TryGetValue(id, out node);
        }
    }
}
