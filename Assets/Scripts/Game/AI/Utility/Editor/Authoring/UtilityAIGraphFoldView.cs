using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using CQC.Game.AI.Utility.Editor.Nodes;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Utility.Editor.Authoring
{
    /// <summary>
    /// Hides the nodes and wires folded away by Utility nodes (see <see cref="InputFolding"/>) in every open Utility AI
    /// graph window, and adds Fold / Unfold Inputs to a Utility node's right-click menu.
    /// <para>
    /// Graph Toolkit has no public API for hiding nodes, so this reaches its internal view classes by reflection. If
    /// Unity renames them it logs one warning and does nothing; the Fold Inputs option and compilation are unaffected.
    /// </para>
    /// </summary>
    [InitializeOnLoad]
    [NoAutoStaticsCleanup] // Editor-only; reflection handles and the open-view set.
    internal static class UtilityAIGraphFoldView
    {
        private const string FoldedClass = "cqc-folded";
        private const double RefreshInterval = 0.2;

        private static readonly Reflected s_Api = Reflected.Resolve();
        private static readonly HashSet<VisualElement> s_HookedViews = new();
        private static readonly HashSet<INode> s_Hidden = new();
        private static readonly List<VisualElement> s_Elements = new();
        private static readonly List<object> s_Deselect = new();
        private static double s_NextRefresh;

        static UtilityAIGraphFoldView()
        {
            if (s_Api != null)
                EditorApplication.update += Update;
        }

        private static void Update()
        {
            if (EditorApplication.timeSinceStartup < s_NextRefresh)
                return;
            s_NextRefresh = EditorApplication.timeSinceStartup + RefreshInterval;

            s_HookedViews.RemoveWhere(view => view.panel == null);
            foreach (Object window in Resources.FindObjectsOfTypeAll(s_Api.WindowType))
            {
                if (s_Api.WindowGraphView.GetValue(window) is VisualElement view && s_Api.GraphOf(view) is UtilityAIGraph graph)
                    Apply(view, graph);
            }
        }

        private static void Apply(VisualElement view, UtilityAIGraph graph)
        {
            if (s_HookedViews.Add(view))
                view.RegisterCallback<ContextualMenuPopulateEvent>(OnContextMenu);

            s_Hidden.Clear();
            InputFolding.CollectHidden(graph, s_Hidden);

            s_Deselect.Clear();
            s_Elements.Clear();
            view.Query<VisualElement>().ToList(s_Elements);
            foreach (VisualElement element in s_Elements)
            {
                if (!s_Api.GraphElementType.IsInstanceOfType(element))
                    continue;
                object model = s_Api.ElementModel.GetValue(element);
                bool hide = s_Hidden.Count > 0 && s_Api.TouchesAny(model, s_Hidden);
                if (hide != element.ClassListContains(FoldedClass))
                {
                    element.EnableInClassList(FoldedClass, hide);
                    element.style.display = hide ? DisplayStyle.None : StyleKeyword.Null;
                }
                if (hide && s_Api.IsSelected(element))
                    s_Deselect.Add(model);
            }

            // Hidden nodes stay selectable by marquee or Select All; drop them so they can't be deleted unseen.
            if (s_Deselect.Count > 0)
                s_Api.Deselect(view, s_Deselect);
        }

        private static void OnContextMenu(ContextualMenuPopulateEvent evt)
        {
            for (VisualElement element = evt.target as VisualElement; element != null; element = element.parent)
            {
                if (!s_Api.GraphElementType.IsInstanceOfType(element))
                    continue;
                if (s_Api.NodeOf(s_Api.ElementModel.GetValue(element)) is UtilityNode utility)
                {
                    bool folded = InputFolding.IsFolded(utility);
                    evt.menu.AppendSeparator();
                    evt.menu.AppendAction(folded ? "Unfold Inputs" : "Fold Inputs", _ => utility.SetFolded(!folded));
                }
                return;
            }
        }

        /// <summary>The Graph Toolkit internals this needs, looked up once; null if any is missing.</summary>
        private sealed class Reflected
        {
            private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            public Type WindowType;
            public Type GraphElementType;
            public PropertyInfo WindowGraphView;
            public PropertyInfo ElementModel;
            private PropertyInfo m_ViewGraphModel;
            private PropertyInfo m_GraphModelGraph;
            private PropertyInfo m_NodeModelNode;
            private PropertyInfo m_WireFrom;
            private PropertyInfo m_WireTo;
            private PropertyInfo m_PortNode;
            private MethodInfo m_IsSelected;
            private MethodInfo m_Dispatch;
            private ConstructorInfo m_SelectCommand;
            private object m_RemoveMode;
            private Type m_ModelType;

            public static Reflected Resolve()
            {
                try
                {
                    Assembly assembly = typeof(Graph).Assembly;
                    Type Find(string name) => assembly.GetType("Unity.GraphToolkit.Editor." + name, true);

                    Type selectCommand = Find("SelectElementsCommand");
                    Type modelType = Find("GraphElementModel");
                    ConstructorInfo constructor = selectCommand.GetConstructor(Flags, null,
                        new[] { selectCommand.GetNestedType("SelectionMode", Flags), modelType.MakeArrayType() }, null);
                    var api = new Reflected
                    {
                        WindowType = Find("GraphViewEditorWindow"),
                        GraphElementType = Find("GraphElement"),
                        m_ModelType = modelType,
                        m_SelectCommand = constructor,
                        m_RemoveMode = Enum.Parse(selectCommand.GetNestedType("SelectionMode", Flags), "Remove"),
                        m_IsSelected = Find("GraphElement").GetMethod("IsSelected", Flags, null, Type.EmptyTypes, null),
                        m_Dispatch = Find("RootView").GetMethod("Dispatch", Flags),
                    };
                    api.WindowGraphView = api.WindowType.GetProperty("GraphView", Flags);
                    api.ElementModel = api.GraphElementType.GetProperty("GraphElementModel", Flags);
                    api.m_ViewGraphModel = Find("GraphView").GetProperty("GraphModel", Flags);
                    api.m_GraphModelGraph = assembly.GetType("Unity.GraphToolkit.Editor.Implementation.GraphModelImp", true).GetProperty("Graph", Flags);
                    api.m_NodeModelNode = assembly.GetType("Unity.GraphToolkit.Editor.Implementation.UserNodeModelImp", true).GetProperty("Node", Flags);
                    Type wire = Find("WireModel");
                    api.m_WireFrom = wire.GetProperty("FromPort", Flags);
                    api.m_WireTo = wire.GetProperty("ToPort", Flags);
                    api.m_PortNode = Find("PortModel").GetProperty("NodeModel", Flags);

                    if (api.WindowGraphView == null || api.ElementModel == null || api.m_ViewGraphModel == null ||
                        api.m_GraphModelGraph == null || api.m_NodeModelNode == null || api.m_WireFrom == null ||
                        api.m_WireTo == null || api.m_PortNode == null || api.m_IsSelected == null ||
                        api.m_Dispatch == null || api.m_SelectCommand == null)
                        throw new MissingMemberException("A Graph Toolkit member was renamed or removed.");
                    return api;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"Utility AI graph: Fold Inputs can't hide nodes in this Unity version ({exception.Message}).");
                    return null;
                }
            }

            public Graph GraphOf(VisualElement view)
            {
                object graphModel = m_ViewGraphModel.GetValue(view);
                return graphModel != null && m_GraphModelGraph.DeclaringType.IsInstanceOfType(graphModel)
                    ? m_GraphModelGraph.GetValue(graphModel) as Graph
                    : null;
            }

            /// <summary>The user node behind a node model; null for wires, placemats, sticky notes…</summary>
            public INode NodeOf(object model) =>
                model != null && m_NodeModelNode.DeclaringType.IsInstanceOfType(model) ? m_NodeModelNode.GetValue(model) as INode : null;

            /// <summary>True for a node in <paramref name="nodes"/>, or a wire with either end on one.</summary>
            public bool TouchesAny(object model, HashSet<INode> nodes)
            {
                if (model == null)
                    return false;
                if (m_WireFrom.DeclaringType.IsInstanceOfType(model))
                    return nodes.Contains(PortNode(m_WireFrom.GetValue(model))) || nodes.Contains(PortNode(m_WireTo.GetValue(model)));
                INode node = NodeOf(model);
                return node != null && nodes.Contains(node);
            }

            private INode PortNode(object port) => port != null ? NodeOf(m_PortNode.GetValue(port)) : null;

            public bool IsSelected(VisualElement element) => (bool)m_IsSelected.Invoke(element, null);

            public void Deselect(VisualElement view, List<object> models)
            {
                Array array = Array.CreateInstance(m_ModelType, models.Count);
                for (int i = 0; i < models.Count; i++)
                    array.SetValue(models[i], i);
                object command = m_SelectCommand.Invoke(new[] { m_RemoveMode, array });
                ParameterInfo[] parameters = m_Dispatch.GetParameters();
                var arguments = new object[parameters.Length];
                arguments[0] = command;
                for (int i = 1; i < parameters.Length; i++)
                {
                    Type type = parameters[i].ParameterType;
                    arguments[i] = type.IsValueType ? Activator.CreateInstance(type) : null;
                }
                m_Dispatch.Invoke(view, arguments);
            }
        }
    }
}
