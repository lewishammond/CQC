using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace CQC.Game.AI.Editor
{
    /// <summary>Compiles <c>.botbrain</c> graphs into <see cref="BotBrain"/> assets.</summary>
    [ScriptedImporter(1, BotBrainGraph.Extension)]
    internal sealed class BotBrainImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            ctx.DependsOnCustomDependency(BotTypeLibrary.CustomDependencyName);
            var graph = GraphDatabase.LoadGraphForImporter<BotBrainGraph>(ctx.assetPath);
            if (graph == null) {
                ctx.LogImportError($"Couldn't read the bot brain graph at {ctx.assetPath}.");
                return;
            }

            var brain = BrainGraphCompiler.Compile(graph, new ImportDiagnostics(ctx), out var parts);
            foreach (var part in parts) {
                string partPath = GraphDatabase.GetGraphAssetPath(part);
                if (!string.IsNullOrEmpty(partPath))
                    ctx.DependsOnSourceAsset(partPath);
            }

            if (brain == null) {
                // Keep an empty brain so references to the asset survive until the errors are fixed.
                brain = ScriptableObject.CreateInstance<BotBrain>();
            }
            brain.name = System.IO.Path.GetFileNameWithoutExtension(ctx.assetPath);
            ctx.AddObjectToAsset("Brain", brain);
            ctx.SetMainObject(brain);
        }

        private sealed class ImportDiagnostics : IBrainDiagnostics
        {
            private readonly AssetImportContext ctx;

            public ImportDiagnostics(AssetImportContext ctx)
            {
                this.ctx = ctx;
            }

            public void Error(string message, INode node) => ctx.LogImportError(Describe(message, node));
            public void Warning(string message, INode node) => ctx.LogImportWarning(Describe(message, node));

            private string Describe(string message, INode node) =>
                node != null ? $"{System.IO.Path.GetFileName(ctx.assetPath)} › {node.Title}: {message}" : $"{System.IO.Path.GetFileName(ctx.assetPath)}: {message}";
        }
    }

    /// <summary>Brain parts are only used through brains; this importer just keeps them as assets.</summary>
    [ScriptedImporter(1, BotBrainPartGraph.Extension)]
    internal sealed class BotBrainPartImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var marker = ScriptableObject.CreateInstance<BotBrainPart>();
            marker.name = System.IO.Path.GetFileNameWithoutExtension(ctx.assetPath);
            ctx.AddObjectToAsset("Part", marker);
            ctx.SetMainObject(marker);
        }
    }
}
