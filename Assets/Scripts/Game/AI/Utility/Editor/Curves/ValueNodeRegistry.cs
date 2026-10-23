using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using CQC.Game.AI.Utility.Editor.Nodes;

namespace CQC.Game.AI.Utility.Editor.Curves
{
    /// <summary>
    /// Finds an open Value node by id, so the curve editor can change it through the node (Graph Toolkit only picks up
    /// option changes made that way). Nodes add themselves whenever the graph refreshes them.
    /// </summary>
    [NoAutoStaticsCleanup] // Editor-only; holds weak references.
    public static class ValueNodeRegistry
    {
        private static readonly Dictionary<Hash128, WeakReference<ValueNode>> s_Nodes = new();

        /// <summary>Raised with the node's id after the curve editor changes its curve, so previews redraw.</summary>
        public static event Action<Hash128> CurveChanged;

        public static void NotifyCurveChanged(Hash128 id) => CurveChanged?.Invoke(id);

        public static void Register(ValueNode node) => s_Nodes[node.ID] = new WeakReference<ValueNode>(node);

        public static ValueNode Find(Hash128 id) =>
            s_Nodes.TryGetValue(id, out WeakReference<ValueNode> reference) && reference.TryGetTarget(out ValueNode node) ? node : null;
    }
}
