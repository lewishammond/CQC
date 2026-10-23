using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.GraphToolkit.Editor;

namespace CQC.Game.AI.Utility.Editor.Nodes
{
    /// <summary>
    /// Keeps a node type out of the graph's add-node menu while code (tests) can still add it. Graph Toolkit lists every
    /// <c>[UseWithGraph]</c> node and has no public way to hide one, so <see cref="Apply"/> filters its internal list.
    /// If Graph Toolkit changes, this quietly does nothing and the nodes show again.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class HideInNodeMenuAttribute : Attribute
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        internal static void Apply(Graph graph)
        {
            object model = typeof(Graph).GetField("m_Implementation", Flags)?.GetValue(graph);
            FieldInfo field = model?.GetType().GetField("m_SupportedNodes", Flags);
            // Reading the property builds the list if it hasn't been yet.
            if (field == null || !(model.GetType().GetProperty("SupportedNodes", Flags)?.GetValue(model) is IReadOnlyList<Type> nodes))
                return;

            var shown = new List<Type>(nodes.Count);
            foreach (Type type in nodes)
            {
                if (!IsDefined(type, typeof(HideInNodeMenuAttribute), false))
                    shown.Add(type);
            }
            if (shown.Count != nodes.Count && field.FieldType.IsAssignableFrom(shown.GetType()))
                field.SetValue(model, shown);
        }
    }
}
