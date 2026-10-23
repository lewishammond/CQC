using System.Collections.Generic;
using Unity.GraphToolkit.Editor;

namespace CQC.Game.AI.Utility.Editor.Nodes
{
    /// <summary>
    /// Which nodes a folded Utility hides: everything wired, directly or further upstream, into its inputs, except nodes
    /// that also feed something outside the fold (those stay visible so no wire dangles). Pure graph logic; the view side
    /// lives in <c>UtilityAIGraphFoldView</c>.
    /// </summary>
    public static class InputFolding
    {
        public static bool IsFolded(INode node) =>
            node is UtilityNode utility && GraphValues.ReadOption(utility, UtilityNode.FoldInputsOption, false);

        /// <summary>Adds every node hidden by any folded Utility in <paramref name="graph"/> to <paramref name="hidden"/>.</summary>
        public static void CollectHidden(Graph graph, HashSet<INode> hidden)
        {
            var folded = new HashSet<INode>();
            foreach (INode node in graph.GetNodes())
            {
                if (!IsFolded(node))
                    continue;
                folded.Clear();
                CollectFolded(node, folded);
                hidden.UnionWith(folded);
            }
        }

        /// <summary>The nodes <paramref name="owner"/> hides when folded (whether or not it currently is).</summary>
        public static void CollectFolded(INode owner, HashSet<INode> folded)
        {
            var ports = new List<IPort>();
            var open = new Stack<INode>();
            open.Push(owner);
            while (open.Count > 0)
            {
                INode node = open.Pop();
                for (int i = 0; i < node.InputPortCount; i++)
                {
                    ports.Clear();
                    node.GetInputPort(i).GetConnectedPorts(ports);
                    foreach (IPort port in ports)
                    {
                        INode source = port.GetNode();
                        if (source != owner && !(source is UtilityNode) && !(source is BrainNode) && folded.Add(source))
                            open.Push(source);
                    }
                }
            }

            // Drop shared nodes until none is left that feeds something outside the fold.
            var shared = new List<INode>();
            do
            {
                shared.Clear();
                foreach (INode node in folded)
                {
                    if (FeedsOutside(node, owner, folded, ports))
                        shared.Add(node);
                }
                folded.ExceptWith(shared);
            }
            while (shared.Count > 0);
        }

        private static bool FeedsOutside(INode node, INode owner, HashSet<INode> folded, List<IPort> ports)
        {
            for (int i = 0; i < node.OutputPortCount; i++)
            {
                ports.Clear();
                node.GetOutputPort(i).GetConnectedPorts(ports);
                foreach (IPort port in ports)
                {
                    INode target = port.GetNode();
                    if (target != owner && !folded.Contains(target))
                        return true;
                }
            }
            return false;
        }
    }
}
