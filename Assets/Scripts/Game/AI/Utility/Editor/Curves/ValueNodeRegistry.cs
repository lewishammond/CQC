using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.AI.Utility.Editor
{
    /// <summary>
    /// Finds an open Value node by id, so the curve editor can change it through the node (Graph Toolkit only picks up
    /// option changes made that way). Nodes add themselves whenever the graph refreshes them.
    /// </summary>
    [NoAutoStaticsCleanup] // Editor-only; holds weak references.
    public static class ValueNodeRegistry
    {
        private static readonly Dictionary<Hash128, WeakReference<ValueNode>> s_Nodes = new();

        public static void Register(ValueNode node) => s_Nodes[node.ID] = new WeakReference<ValueNode>(node);

        public static ValueNode Find(Hash128 id) =>
            s_Nodes.TryGetValue(id, out WeakReference<ValueNode> reference) && reference.TryGetTarget(out ValueNode node) ? node : null;
    }
}
