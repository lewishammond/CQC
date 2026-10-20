using System.Collections.Generic;
using System.Linq;
using CQC.Game.AI.Utility.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class UtilityAIGraphImporterTests
    {
        private const string Folder = "Assets/Temp/UtilityAITests";
        private const string GraphPath = Folder + "/Test." + UtilityAIGraph.Extension;

        private sealed class CollectingReport : UtilityAIGraphCompiler.IReport
        {
            public readonly List<string> Errors = new();
            public readonly List<string> Warnings = new();
            public void Warning(string message, object context) => Warnings.Add(message);
            public void Error(string message, object context) => Errors.Add(message);
        }

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Temp", "UtilityAITests");
        }

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(Folder);

        private static UtilityBrainId CreateBrainId()
        {
            var id = ScriptableObject.CreateInstance<UtilityBrainId>();
            AssetDatabase.CreateAsset(id, Folder + "/Move.asset");
            return id;
        }

        private static UtilityNode AddUtility(UtilityAIGraph graph, string name)
        {
            var node = new UtilityNode();
            graph.AddNode(node);
            node.GetNodeOptionByName(UtilityNode.NameOption).TrySetValue(name);
            return node;
        }

        [Test]
        public void Import_CompilesUtilitiesBrainsAndMathChains()
        {
            UtilityBrainId id = CreateBrainId();
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);

            UtilityNode attack = AddUtility(graph, "Attack");
            UtilityNode flee = AddUtility(graph, "Flee");
            var invert = new InvertNode();
            graph.AddNode(invert);
            var brain = new BrainNode();
            graph.AddNode(brain);
            brain.GetInputPortByName(BrainNode.IdPort).TrySetValue(id);

            System.Type minCombinerNode = TypeCache.GetTypesDerivedFrom<CombinerNode>()
                .Single(t => !t.IsAbstract && ((CombinerNode)System.Activator.CreateInstance(t)).StrategyType == typeof(MinCombiner));
            var combiner = (CombinerNode)System.Activator.CreateInstance(minCombinerNode);
            graph.AddNode(combiner);

            graph.Connect(combiner.GetOutputPortByName(StrategyNode.OutputPort), attack.GetInputPortByName(UtilityNode.CombinerPort));
            graph.Connect(attack.GetOutputPortByName(UtilityNode.ScorePort), invert.GetInputPortByName(MathNode.APort));
            graph.Connect(invert.GetOutputPortByName(MathNode.OutputPort), brain.GetInputPortByName(BrainNode.OptionsPort));
            graph.Connect(flee.GetOutputPortByName(UtilityNode.ScorePort), brain.GetInputPortByName(BrainNode.OptionsPort));
            GraphDatabase.SaveGraph(graph);
            AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceUpdate);

            var asset = AssetDatabase.LoadAssetAtPath<UtilityGraphAsset>(GraphPath);
            Assert.That(asset, Is.Not.Null);
            Assert.That(asset.Utilities.Select(u => u.Name), Is.EquivalentTo(new[] { "Attack", "Flee" }));
            int attackIndex = asset.Utilities.ToList().FindIndex(u => u.Name == "Attack");
            Assert.That(((GraphUtility)asset.Utilities[attackIndex]).Combiner, Is.TypeOf<MinCombiner>());

            Assert.That(asset.Brains, Has.Count.EqualTo(1));
            BrainDefinition definition = asset.Brains[0];
            Assert.That(definition.Id, Is.EqualTo(id));
            Assert.That(definition.Options, Has.Count.EqualTo(2));

            BrainOption chained = definition.Options.Single(o => o.Utility == attackIndex);
            Assert.That(chained.Program.Ops.ToArray().Select(op => op.Code),
                Is.EqualTo(new[] { ScoreOpCode.Utility, ScoreOpCode.Invert }));
            Assert.That(definition.Options.Single(o => o.Utility != attackIndex).Program.IsEmpty, Is.True);
        }

        [Test]
        public void Validation_FlagsChainWithoutPrimaryUtility()
        {
            CreateBrainId();
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var invert = new InvertNode();
            graph.AddNode(invert);
            var brain = new BrainNode();
            graph.AddNode(brain);
            graph.Connect(invert.GetOutputPortByName(MathNode.OutputPort), brain.GetInputPortByName(BrainNode.OptionsPort));

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);

            Assert.That(report.Errors, Has.Some.Contains("trace back to a Utility"));
            Assert.That(report.Errors, Has.Some.Contains("no Brain Id"));
        }

        [Test]
        public void Validation_WarnsAboutUnwiredUtility()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            AddUtility(graph, "Lonely");

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);

            Assert.That(report.Warnings, Has.Some.Contains("'Lonely' is not wired"));
        }
    }
}
