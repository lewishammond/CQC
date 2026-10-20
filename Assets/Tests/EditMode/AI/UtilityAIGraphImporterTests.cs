using System;
using System.Collections.Generic;
using System.Linq;
using CQC.Game.AI.Utility.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Utility.Tests
{
    // Hand-written stand-ins for generated nodes, pointing at the test doubles. Graph Toolkit only accepts nodes with
    // [UseWithGraph], so they are listed under "Tests" in the editor's node search.

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Tests", null, "Test Utility")]
    public sealed class TestUtilityNode : UtilityNode
    {
        public override string RuntimeTypeName => typeof(TestUtility).AssemblyQualifiedName;
        public override string DisplayTitle => "Test Utility";
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Tests", null, "Test Value")]
    public sealed class TestValueNode : ValueNode
    {
        public override string RuntimeTypeName => typeof(FakeValueProvider).AssemblyQualifiedName;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), Node("Tests", null, "Test Precondition")]
    public sealed class TestPreconditionNode : PreconditionNode
    {
        public override string RuntimeTypeName => typeof(FakePrecondition).AssemblyQualifiedName;
    }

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
            if (!AssetDatabase.IsValidFolder("Assets/Temp"))
                AssetDatabase.CreateFolder("Assets", "Temp");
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

        private static T Add<T>(UtilityAIGraph graph) where T : Node, new()
        {
            var node = new T();
            graph.AddNode(node);
            return node;
        }

        [Test]
        public void Import_CompilesUtilitiesInputsRequirementsAndBrains()
        {
            UtilityBrainId id = CreateBrainId();
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);

            var utility = Add<TestUtilityNode>(graph);
            var value = Add<TestValueNode>(graph);
            var precondition = Add<TestPreconditionNode>(graph);
            var brain = Add<BrainNode>(graph);
            brain.GetInputPortByName(BrainNode.IdPort).TrySetValue(id);
            utility.GetInputPortByName(UtilityNode.WeightPort).TrySetValue(2f);
            value.GetInputPortByName(TypedNode.FieldPrefix + nameof(FakeValueProvider.Value)).TrySetValue(0.25f);
            value.SetCurve(AnimationCurve.Linear(0f, 1f, 1f, 0f));

            graph.Connect(value.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.InputsPort));
            graph.Connect(precondition.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.RequiresPort));
            graph.Connect(utility.GetOutputPortByName(TypedNode.OutputPort), brain.GetInputPortByName(BrainNode.OptionsPort));
            GraphDatabase.SaveGraph(graph);
            AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceUpdate);

            var asset = AssetDatabase.LoadAssetAtPath<UtilityGraphAsset>(GraphPath);
            Assert.That(asset, Is.Not.Null);
            Assert.That(asset.Utilities, Has.Count.EqualTo(1));
            Utility compiled = asset.Utilities[0];
            Assert.That(compiled, Is.TypeOf<TestUtility>());
            Assert.That(compiled.Name, Is.EqualTo("Test Utility"));
            Assert.That(compiled.Weight, Is.EqualTo(2f));
            Assert.That(compiled.Requires.Single(), Is.TypeOf<FakePrecondition>());

            UtilityInput input = compiled.Inputs.Single();
            Assert.That(((FakeValueProvider)input.Provider).Value, Is.EqualTo(0.25f));
            Assert.That(input.Curve.Evaluate(0.25f), Is.EqualTo(0.75f).Within(1e-4f), "The node's curve is used.");

            Assert.That(asset.Brains.Single().Id, Is.EqualTo(id));
            Assert.That(asset.Brains.Single().Options, Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void UtilityBaseFields_AreNotPorts()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<TestUtilityNode>(graph);
            Assert.That(utility.GetInputPorts().Select(p => p.Name),
                Is.EquivalentTo(new[] { UtilityNode.InputsPort, UtilityNode.RequiresPort, UtilityNode.WeightPort }));
        }

        [Test]
        public void Validation_FlagsMissingBrainIdAndUnwiredUtility()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            Add<TestUtilityNode>(graph);
            Add<BrainNode>(graph);

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);

            Assert.That(report.Errors, Has.Some.Contains("no Brain Id"));
            Assert.That(report.Warnings, Has.Some.Contains("'Test Utility' is not wired"));
            Assert.That(report.Warnings, Has.Some.Contains("no utilities wired"));
        }
    }
}
