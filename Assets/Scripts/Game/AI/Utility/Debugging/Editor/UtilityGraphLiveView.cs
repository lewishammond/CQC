using System.Collections.Generic;
using Unity.GraphToolkit.Editor;
using Unity.GraphToolkit.Editor.GraphVisualization;
using UnityEditor;
using UnityEngine;
using CQC.Game.AI.Utility.Editor.Authoring;
using CQC.Game.AI.Utility.Editor.Curves;
using CQC.Game.AI.Utility.Editor.Nodes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.AI.Utility.Scoring;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Utility.Debugging.Editor
{
    /// <summary>
    /// Paints a live agent's scores onto its open graph: numbers on output ports, score fill bars on node accents, the
    /// winning wire into each Brain highlighted and the losing ones faded. Only draws while the graph window is open.
    /// </summary>
    internal sealed class UtilityGraphLiveView
    {
        private const float FadedOpacity = 0.35f;
        private const float WinnerWidth = 4f;
        private const float WinnerAnimationSpeed = 1f;

        private readonly Dictionary<Hash128, INode> m_Nodes = new();
        private readonly Dictionary<int, int> m_Winners = new();
        private UtilityAgent m_Agent;
        private UtilityAIGraph m_Graph;
        private Context m_Context;
        private bool m_OwnsContext;

        public void Show(UtilityAgent agent)
        {
            Clear();
            m_Agent = agent;
            if (agent == null || agent.Graph == null)
                return;

            string path = AssetDatabase.GetAssetPath(agent.Graph);
            m_Graph = string.IsNullOrEmpty(path) ? null : GraphDatabase.LoadGraph<UtilityAIGraph>(path);
            if (m_Graph == null)
                return;
            foreach (INode node in m_Graph.GetNodes())
                m_Nodes[node.ID] = node;
        }

        public void Clear()
        {
            if (m_Context != null && m_Context.IsValid)
            {
                m_Context.ClearAllVisualization();
                if (m_OwnsContext)
                    m_Context.Dispose();
            }
            m_Context = null;
            m_OwnsContext = false;
            m_Graph = null;
            m_Agent = null;
            m_Nodes.Clear();
            m_Winners.Clear();
            ResponseCurveLiveValues.Clear();
        }

        public void Refresh()
        {
            UtilityBrainSet set = m_Agent != null ? m_Agent.BrainSet : null;
            if (set == null || !EnsureContext() || !m_Context.IsGraphLoaded)
                return;

            for (int i = 0; i < set.UtilityCount; i++)
                PaintUtility(i, set.GetUtility(i), set.GetUtilityTrace(i));
            foreach (UtilityBrain brain in set.Brains)
                PaintBrain(set, brain);
        }

        private bool EnsureContext()
        {
            if (m_Graph == null)
                return false;
            if (m_Context != null && m_Context.IsValid)
                return true;

            m_Context = Registry.GetActiveContext(m_Graph.ID);
            m_OwnsContext = m_Context == null;
            if (m_OwnsContext)
                m_Context = Registry.CreateVisualizationContext(m_Graph.ID);
            m_Winners.Clear();
            return m_Context != null;
        }

        private void PaintUtility(int index, Utility utility, UtilityScoreTrace trace)
        {
            if (utility == null || !m_Nodes.TryGetValue(utility.NodeId, out INode node))
                return;

            bool blocked = trace.FailedPrecondition >= 0;
            bool noTargets = trace.TargetCount == 0;
            Object target = m_Agent.BrainSet.GetLastUtilityTarget(index);
            string score = target != null ? $"{Format(trace.Score)} @ {target.name}" : Format(trace.Score);
            SetPreview(node.GetOutputPortByName(TypedNode.OutputPort), noTargets ? "no targets" : blocked ? "blocked" : score);
            SetFill(node, blocked || noTargets ? 0f : trace.Score);
            if (utility.Targets != null && m_Nodes.TryGetValue(utility.TargetNodeId, out INode targetNode))
                SetPreview(targetNode.GetOutputPortByName(TypedNode.OutputPort), $"{Mathf.Max(0, trace.TargetCount)} found");

            int nested = 0;
            for (int i = 0; i < trace.InputCount && i < utility.Inputs.Count; i++)
                PaintInput(utility.Inputs[i], trace.Input(i), trace, ref nested);

            // Preconditions after the failing one were never checked this tick.
            for (int i = 0; i < utility.RequireNodeIds.Count; i++)
            {
                if (!m_Nodes.TryGetValue(utility.RequireNodeIds[i], out INode requireNode))
                    continue;
                string state = !blocked || i < trace.FailedPrecondition ? "pass" : i == trace.FailedPrecondition ? "fail" : "—";
                SetPreview(requireNode.GetOutputPortByName(TypedNode.OutputPort), state);
            }
        }

        /// <summary>Paints an input, then the inputs inside it when it is an operation (same order as they were traced).</summary>
        private void PaintInput(UtilityInput input, InputTrace value, UtilityScoreTrace trace, ref int nested)
        {
            if (m_Nodes.TryGetValue(input.NodeId, out INode node))
            {
                string text = input.Provider is ScoreOperation ? Format(value.Score) : $"{Format(value.Raw)} → {Format(value.Score)}";
                if (input.HasCurve)
                    ResponseCurveLiveValues.Report(input.NodeId, value.Raw);
                SetPreview(node.GetOutputPortByName(TypedNode.OutputPort), text);
                SetFill(node, value.Score);
            }
            if (!(input.Provider is ScoreOperation operation))
                return;
            foreach (UtilityInput child in operation.Inputs)
            {
                int slot = nested++;
                if (slot >= trace.NestedCapacity)
                    return;
                PaintInput(child, trace.Nested(slot), trace, ref nested);
            }
        }

        private void PaintBrain(UtilityBrainSet set, UtilityBrain brain)
        {
            if (!m_Nodes.TryGetValue(brain.Definition.NodeId, out INode node))
                return;
            IPort options = node.GetInputPortByName(BrainNode.OptionsPort);
            if (options == null)
                return;

            BrainDecision current = brain.Current;
            string action = current.Action != null ? $" → {current.Action.name}" : string.Empty;
            if (current.Target != null)
                action += $" @ {current.Target.name}";
            SetPreview(options, current.HasWinner ? $"{current.OptionName}{action} {Format(current.Score)}" : "no winner");

            int winner = current.HasWinner ? current.Option : -1;
            if (m_Winners.TryGetValue(brain.Index, out int shown) && shown == winner)
                return;
            m_Winners[brain.Index] = winner;

            for (int option = 0; option < brain.Definition.Options.Count; option++)
            {
                Utility utility = set.GetUtility(brain.Definition.Options[option]);
                if (utility == null || !m_Nodes.TryGetValue(utility.NodeId, out INode utilityNode))
                    continue;
                IPort output = utilityNode.GetOutputPortByName(TypedNode.OutputPort);
                if (output == null)
                    continue;

                WireReference wire = m_Context.GetWireReference(output.ID, options.ID);
                wire.ClearCustomization();
                if (option == winner)
                {
                    wire.WidthOverride = WinnerWidth;
                    m_Context.Motion.Play(wire, WinnerAnimationSpeed);
                }
                else
                {
                    m_Context.Motion.Stop(wire);
                    wire.Opacity = FadedOpacity;
                }
            }
        }

        private void SetPreview(IPort port, string text)
        {
            if (port != null)
                m_Context.GetPortReference(port.ID).SetPreview(text);
        }

        private void SetFill(INode node, float score)
        {
            NodeReference reference = m_Context.GetNodeReference(node.ID);
            try {
                reference.FillAmount = Mathf.Clamp01(score) * 100f;
            } catch (System.ArgumentException) {
                // The node has no fill-capable view (not built yet, folded away, or the open graph is out of date).
            }
        }

        private static string Format(float value) => value.ToString("0.##");
    }
}
