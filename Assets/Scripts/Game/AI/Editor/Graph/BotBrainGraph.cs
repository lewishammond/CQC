using System;
using System.Collections.Generic;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;

namespace CQC.Game.AI.Editor
{
    /// <summary>
    /// A bot brain: action nodes (what the bot can do) with consideration blocks (when it's a good idea). Saved as a
    /// <c>.botbrain</c> file and imported as a <see cref="BotBrain"/> that bots and difficulty profiles use.
    /// </summary>
    [Serializable]
    [Graph(Extension, GraphOptions.SupportsSubgraphs)]
    internal sealed class BotBrainGraph : Graph
    {
        public const string Extension = "botbrain";

        [MenuItem("Assets/Create/AI/Bot Brain", priority = 300)]
        private static void CreateAsset() => GraphDatabase.PromptInProjectBrowserToCreateNewAsset<BotBrainGraph>("New Bot Brain");

        protected override IEnumerable<Type> BuildAvailableVariableTypes(IReadOnlyCollection<Type> baseSupportedTypes) =>
            BotGraphTypes.VariableTypes;

        protected override IEnumerable<Type> BuildAvailableConstantTypes(IReadOnlyCollection<Type> baseSupportedTypes) =>
            BotGraphTypes.VariableTypes;

        public override bool IsConnectionAllowed(IPort output, IPort input) => BotGraphTypes.CanConnect(output, input);

        public override void OnGraphChanged(GraphLogger graphLogger) => BrainGraphCompiler.Validate(this, graphLogger);
    }

    /// <summary>
    /// A reusable piece of a brain (e.g. "Threat Level"): Input variables become ports on the node that uses it,
    /// Output variables become its results. Saved as a <c>.botbrainpart</c> file.
    /// </summary>
    [Serializable]
    [Graph(Extension)]
    [Subgraph(typeof(BotBrainGraph))]
    internal sealed class BotBrainPartGraph : Graph
    {
        public const string Extension = "botbrainpart";

        [MenuItem("Assets/Create/AI/Bot Brain Part", priority = 301)]
        private static void CreateAsset() => GraphDatabase.PromptInProjectBrowserToCreateNewAsset<BotBrainPartGraph>("New Bot Brain Part");

        protected override IEnumerable<Type> BuildAvailableVariableTypes(IReadOnlyCollection<Type> baseSupportedTypes) =>
            BotGraphTypes.VariableTypes;

        protected override IEnumerable<Type> BuildAvailableConstantTypes(IReadOnlyCollection<Type> baseSupportedTypes) =>
            BotGraphTypes.VariableTypes;

        public override bool IsConnectionAllowed(IPort output, IPort input) => BotGraphTypes.CanConnect(output, input);

        public override void OnGraphChanged(GraphLogger graphLogger) => BrainGraphCompiler.ValidatePart(this, graphLogger);
    }

    internal static class BotGraphTypes
    {
        [NoAutoStaticsCleanup] public static readonly Type[] VariableTypes = { typeof(float), typeof(int), typeof(bool) };

        /// <summary>Numbers, whole numbers and true/false all plug into each other (true = 1).</summary>
        public static bool CanConnect(IPort output, IPort input) => IsNumber(output.DataType) && IsNumber(input.DataType);

        public static bool IsNumber(Type type) => type == typeof(float) || type == typeof(int) || type == typeof(bool);
    }
}
