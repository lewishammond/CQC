using System;
using System.Collections.Generic;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using CQC.Game.AI.Utility.Editor.Curves;
using CQC.Game.AI.Utility.Editor.Nodes;

namespace CQC.Game.AI.Utility.Editor.Authoring
{
    /// <summary>
    /// The Utility AI graph (<c>.utilityai</c>). Only node types marked <c>[UseWithGraph(typeof(UtilityAIGraph))]</c>
    /// appear; Utility, Value and Precondition nodes are generated from their runtime attributes by
    /// <see cref="UtilityNodeGenerator"/>. Imported into a <see cref="UtilityGraphAsset"/> by
    /// <see cref="UtilityAIGraphImporter"/>.
    /// </summary>
    [Serializable]
    [Graph(Extension, GraphOptions.DisableAutoInclusionOfNodesFromGraphAssembly | GraphOptions.SupportsSubgraphs)]
    public sealed class UtilityAIGraph : Graph
    {
        public const string Extension = "utilityai";

        [MenuItem("Assets/Create/CQC/AI/Utility AI Graph", priority = -840)]
        private static void CreateAsset() => GraphDatabase.PromptInProjectBrowserToCreateNewAsset<UtilityAIGraph>("New Utility AI");

        /// <summary>Subgraph inputs and outputs can only carry scores, so the blackboard offers just that type.</summary>
        protected override IEnumerable<Type> BuildAvailableVariableTypes(IReadOnlyCollection<Type> supportedTypes) =>
            new[] { typeof(ValueLink) };

        /// <summary>
        /// No constant nodes: settings are typed straight into the ports, and constants of the wire types (Value Link…)
        /// would only clutter the add-node menu.
        /// </summary>
        protected override IEnumerable<Type> BuildAvailableConstantTypes(IReadOnlyCollection<Type> supportedTypes) =>
            Array.Empty<Type>();

        public override void OnEnable()
        {
            base.OnEnable();
            HideInNodeMenuAttribute.Apply(this);
            // So the curve editor can find Value nodes straight after a domain reload, before anything changes.
            foreach (INode node in GetNodes())
            {
                if (node is ValueNode value)
                    ValueNodeRegistry.Register(value);
            }
        }

        public override void OnGraphChanged(GraphLogger logger)
        {
            foreach (INode node in GetNodes())
            {
                if (node is BrainNode brain)
                    brain.RefreshTitle();
                else if (node is ValueNode value)
                    value.RefreshHeader();
                else if (node is PreconditionNode precondition)
                    precondition.RefreshHeader();
                else if (node is ByDifficultyNode byDifficulty)
                    byDifficulty.SyncTypes();
                else if (node is UtilityNode utility)
                    utility.RefreshHeader();
            }
            UtilityAIGraphCompiler.Compile(this, new GraphLoggerReport(logger));
        }

        private sealed class GraphLoggerReport : UtilityAIGraphCompiler.IReport
        {
            private readonly GraphLogger m_Logger;

            public GraphLoggerReport(GraphLogger logger) => m_Logger = logger;

            public void Warning(string message, object context) => m_Logger.LogWarning(message, context);
            public void Error(string message, object context) => m_Logger.LogError(message, context);
        }
    }
}
