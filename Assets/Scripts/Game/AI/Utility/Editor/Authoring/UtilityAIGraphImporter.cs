using Unity.GraphToolkit.Editor;
using UnityEditor.AssetImporters;
using UnityEngine;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Definitions;

namespace CQC.Game.AI.Utility.Editor.Authoring
{
    /// <summary>Compiles a <c>.utilityai</c> graph into a <see cref="UtilityGraphAsset"/> (the asset's main object).</summary>
    [ScriptedImporter(1, UtilityAIGraph.Extension)]
    public sealed class UtilityAIGraphImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var graph = GraphDatabase.LoadGraphForImporter<UtilityAIGraph>(ctx.assetPath);
            var asset = ScriptableObject.CreateInstance<UtilityGraphAsset>();

            if (graph == null)
            {
                ctx.LogImportError($"Could not load Utility AI graph at {ctx.assetPath}.");
            }
            else
            {
                UtilityAIGraphCompiler.Result result = UtilityAIGraphCompiler.Compile(graph, new ImportReport(ctx));
                asset.SetContent(result.Utilities, result.Brains);
                foreach ((UtilityDifficulty difficulty, UtilityAIGraphCompiler.Result variant) in result.Difficulties)
                    asset.AddDifficulty(difficulty, variant.Utilities, variant.Brains);
            }

            ctx.AddObjectToAsset("UtilityGraph", asset);
            ctx.SetMainObject(asset);
        }

        private sealed class ImportReport : UtilityAIGraphCompiler.IReport
        {
            private readonly AssetImportContext m_Context;

            public ImportReport(AssetImportContext context) => m_Context = context;

            public void Warning(string message, object context) => m_Context.LogImportWarning(message);
            public void Error(string message, object context) => m_Context.LogImportError(message);
        }
    }
}
