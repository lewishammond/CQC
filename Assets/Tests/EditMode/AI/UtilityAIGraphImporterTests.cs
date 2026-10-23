using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;
using CQC.Game.AI.Utility.Curves;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Editor.Authoring;
using CQC.Game.AI.Utility.Editor.Nodes;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Scoring;

namespace CQC.Game.AI.Utility.Tests
{
    // Hand-written stand-ins for generated nodes, pointing at the test doubles. [UseWithGraph] lets tests add them;
    // [HideInNodeMenu] keeps them out of the editor's add-node menu.

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), HideInNodeMenu]
    public sealed class TestUtilityNode : UtilityNode
    {
        public override string RuntimeTypeName => typeof(TestUtility).AssemblyQualifiedName;
        public override string DefaultTitle => "Test Utility";
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), HideInNodeMenu]
    public sealed class TestUsesOtherUtilityNode : UtilityNode
    {
        public override string RuntimeTypeName => typeof(UsesOtherUtility).AssemblyQualifiedName;
        public override string DefaultTitle => "Uses Other";
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), HideInNodeMenu]
    public sealed class TestTargetSourceNode : TargetSourceNode
    {
        public override string RuntimeTypeName => typeof(FakeTargetSource).AssemblyQualifiedName;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), HideInNodeMenu]
    public sealed class TestValueNode : ValueNode
    {
        public override string RuntimeTypeName => typeof(FakeValueProvider).AssemblyQualifiedName;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), HideInNodeMenu]
    public sealed class TestTargetValueNode : ValueNode
    {
        public override string RuntimeTypeName => typeof(TargetScoreProvider).AssemblyQualifiedName;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), HideInNodeMenu]
    public sealed class TestTargetPreconditionNode : PreconditionNode
    {
        public override string RuntimeTypeName => typeof(AllowedTargetPrecondition).AssemblyQualifiedName;
    }

    [Serializable, UseWithGraph(typeof(UtilityAIGraph)), HideInNodeMenu]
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
            var action = ScriptableObject.CreateInstance<UtilityActionId>();
            AssetDatabase.CreateAsset(action, Folder + "/Flee.asset");
            utility.GetInputPortByName(UtilityNode.ActionPort).TrySetValue(action);
            value.GetInputPortByName(TypedNode.FieldPrefix + nameof(FakeValueProvider.Value)).TrySetValue(0.25f);
            value.SetCurve(PointsResponseCurve.Linear(0f, 1f, 1f, 0f));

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
            Assert.That(compiled.Action, Is.EqualTo(action));
            Assert.That(compiled.Requires.Single(), Is.TypeOf<FakePrecondition>());

            UtilityInput input = compiled.Inputs.Single();
            Assert.That(((FakeValueProvider)input.Provider).Value, Is.EqualTo(0.25f));
            Assert.That(input.Curve.Evaluate(0.25f), Is.EqualTo(0.75f).Within(1e-4f), "The node's curve is used.");

            Assert.That(asset.Brains.Single().Id, Is.EqualTo(id));
            Assert.That(asset.Brains.Single().Options, Is.EqualTo(new[] { 0 }));

            Assert.That(compiled.NodeId, Is.EqualTo(utility.ID), "Node ids let the debugger paint the graph.");
            Assert.That(input.NodeId, Is.EqualTo(value.ID));
            Assert.That(compiled.RequireNodeIds.Single(), Is.EqualTo(precondition.ID));
            Assert.That(asset.Brains.Single().NodeId, Is.EqualTo(brain.ID));
        }

        [Test]
        public void UtilityBaseFields_AreNotPorts()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<TestUtilityNode>(graph);
            Assert.That(utility.GetInputPorts().Select(p => p.Name),
                Is.EquivalentTo(new[] { UtilityNode.ActionPort, UtilityNode.ForEachPort, UtilityNode.InputsPort, UtilityNode.RequiresPort, UtilityNode.WeightPort, UtilityNode.CommitTimePort, UtilityNode.CooldownPort }));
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
            Assert.That(report.Warnings, Has.Some.Contains("'Test Utility' has no Action"));
        }

        [Test]
        public void Validation_FlagsUnwiredValueAndPrecondition()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            Add<TestValueNode>(graph);
            Add<TestPreconditionNode>(graph);

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);

            Assert.That(report.Warnings.Count(w => w.Contains("isn't wired into a utility")), Is.EqualTo(2));
        }

        [Test]
        public void Validation_FlagsSingleKeyCurve()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<TestUtilityNode>(graph);
            var value = Add<TestValueNode>(graph);
            value.SetCurve(new PointsResponseCurve(new Keyframe(0f, 0.5f)));
            graph.Connect(value.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.InputsPort));

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);

            Assert.That(report.Warnings, Has.Some.Contains("same score"));
        }

        [Test]
        public void Validation_FlagsDeclaredInputThatIsNotWired()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<TestUsesOtherUtilityNode>(graph);
            var value = Add<TestValueNode>(graph);
            graph.Connect(value.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.InputsPort));

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);

            Assert.That(report.Warnings, Has.Some.Contains("'Uses Other' reads OtherValueProvider but no OtherValueProvider node"));
        }

        [Test]
        public void OperationNode_CompilesNestedScoreOperation()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<GenericUtilityNode>(graph);
            var min = Add<MinNode>(graph);
            var max = Add<MaxNode>(graph);
            var a = Add<TestValueNode>(graph);
            var b = Add<TestValueNode>(graph);
            graph.Connect(a.GetOutputPortByName(TypedNode.OutputPort), max.GetInputPortByName(OperationNode.InputsPort));
            graph.Connect(max.GetOutputPortByName(TypedNode.OutputPort), min.GetInputPortByName(OperationNode.InputsPort));
            graph.Connect(b.GetOutputPortByName(TypedNode.OutputPort), min.GetInputPortByName(OperationNode.InputsPort));
            graph.Connect(min.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.InputsPort));

            var report = new CollectingReport();
            UtilityInput input = UtilityAIGraphCompiler.Compile(graph, report).Utilities.Single().Inputs.Single();
            var operation = (ScoreOperation)input.Provider;
            Assert.That(input.HasCurve, Is.False);
            Assert.That(input.NodeId, Is.EqualTo(min.ID));
            Assert.That(operation.Kind, Is.EqualTo(ScoreOperationKind.Min));
            Assert.That(operation.Inputs.Count, Is.EqualTo(2));
            Assert.That(operation.Inputs.Any(i => i.Provider is ScoreOperation { Kind: ScoreOperationKind.Max }));
            Assert.That(report.Warnings, Has.None.Contains("isn't wired"));
        }

        [Test]
        public void OperationNode_WarnsWhenEmptyOrUnwired()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<GenericUtilityNode>(graph);
            var empty = Add<MeanNode>(graph);
            Add<MaxNode>(graph);
            graph.Connect(empty.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.InputsPort));

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);
            Assert.That(report.Warnings, Has.Some.Contains("'Mean' has no inputs"));
            Assert.That(report.Warnings, Has.Some.Contains("'Max' isn't wired into a utility"));
        }

        [Test]
        public void ForEach_CompilesTargetSourceAndSubtitle()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<GenericUtilityNode>(graph);
            var targets = Add<TestTargetSourceNode>(graph);
            graph.Connect(targets.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.ForEachPort));

            var report = new CollectingReport();
            Utility compiled = UtilityAIGraphCompiler.Compile(graph, report).Utilities.Single();
            Assert.That(compiled.Targets, Is.InstanceOf<FakeTargetSource>());
            Assert.That(compiled.TargetNodeId, Is.EqualTo(targets.ID));
            Assert.That(report.Warnings, Has.None.Contains("isn't wired"));

            utility.RefreshHeader();
            Assert.That(utility.Subtitle, Does.Contain("each FakeTargetSource"));
        }

        [Test]
        public void PerTargetNodes_AreLabelled()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var targetValue = Add<TestTargetValueNode>(graph);
            var plainValue = Add<TestValueNode>(graph);
            var targetPrecondition = Add<TestTargetPreconditionNode>(graph);
            var plainPrecondition = Add<TestPreconditionNode>(graph);
            targetValue.RefreshHeader();
            plainValue.RefreshHeader();
            targetPrecondition.RefreshHeader();
            plainPrecondition.RefreshHeader();

            Assert.That(targetValue.Subtitle, Does.StartWith(TypedNode.PerTargetLabel));
            Assert.That(plainValue.Subtitle, Does.Not.Contain(TypedNode.PerTargetLabel));
            Assert.That(targetPrecondition.Subtitle, Is.EqualTo(TypedNode.PerTargetLabel));
            Assert.That(plainPrecondition.Subtitle, Is.Null.Or.Empty);
            Assert.That(targetValue.DefaultColor, Is.EqualTo(UtilityAIGraphStyles.PerTarget));
            Assert.That(targetPrecondition.DefaultColor, Is.EqualTo(UtilityAIGraphStyles.PerTarget));
            Assert.That(plainValue.DefaultColor, Is.EqualTo(UtilityAIGraphStyles.Value));
            Assert.That(targetValue.GetOutputPortByName(TypedNode.OutputPort).DataType, Is.EqualTo(typeof(PerTargetValueLink)),
                "Own wire type, so the wire is coloured like the node.");
            Assert.That(targetPrecondition.GetOutputPortByName(TypedNode.OutputPort).DataType, Is.EqualTo(typeof(PerTargetRequireLink)));
            Assert.That(plainValue.GetOutputPortByName(TypedNode.OutputPort).DataType, Is.EqualTo(typeof(ValueLink)));
        }

        [Test]
        public void PerTargetNode_WithoutForEach_Warns()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<GenericUtilityNode>(graph);
            var precondition = Add<TestTargetPreconditionNode>(graph);
            graph.Connect(precondition.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.RequiresPort));

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);
            Assert.That(report.Warnings, Has.Some.Contains("per-target nodes (AllowedTargetPrecondition) but no For Each"));
        }

        [Test]
        public void ForEach_WarnsUntilAPerTargetNodeIsWired()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<GenericUtilityNode>(graph);
            var targets = Add<TestTargetSourceNode>(graph);
            var plain = Add<TestValueNode>(graph);
            graph.Connect(targets.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.ForEachPort));
            graph.Connect(plain.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.InputsPort));

            var report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);
            Assert.That(report.Warnings, Has.Some.Contains("every target scores the same"));

            // A per-target Value inside an operation counts too.
            var max = Add<MaxNode>(graph);
            var perTarget = Add<TestTargetValueNode>(graph);
            graph.Connect(perTarget.GetOutputPortByName(TypedNode.OutputPort), max.GetInputPortByName(OperationNode.InputsPort));
            graph.Connect(max.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.InputsPort));
            report = new CollectingReport();
            UtilityAIGraphCompiler.Compile(graph, report);
            Assert.That(report.Warnings, Has.None.Contains("every target scores the same"));
            Assert.That(report.Warnings, Has.None.Contains("no For Each"));
        }

        private static UtilityDifficulty Difficulty(string name)
        {
            var difficulty = ScriptableObject.CreateInstance<UtilityDifficulty>();
            difficulty.name = name;
            return difficulty;
        }

        [Test]
        public void ByDifficulty_CompilesACopyPerOverriddenDifficulty()
        {
            UtilityDifficulty hard = Difficulty("Hard");
            try
            {
                var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
                var utility = Add<GenericUtilityNode>(graph);
                var byDifficulty = Add<ByDifficultyNode>(graph);
                Assert.That(byDifficulty.GetNodeOptionByName(ByDifficultyNode.OverridesOption).TrySetValue(new[] { hard }), Is.True);
                byDifficulty.GetInputPortByName(ByDifficultyNode.DefaultPort).TrySetValue(1f);
                Assert.That(byDifficulty.PortFor(hard).DisplayName, Is.EqualTo("Hard"));
                byDifficulty.PortFor(hard).TrySetValue(2f);
                graph.Connect(byDifficulty.GetOutputPortByName(TypedNode.OutputPort), utility.GetInputPortByName(UtilityNode.WeightPort));

                var report = new CollectingReport();
                UtilityAIGraphCompiler.Result result = UtilityAIGraphCompiler.Compile(graph, report);
                Assert.That(result.Utilities.Single().Weight, Is.EqualTo(1f), "Default copy.");
                Assert.That(result.Difficulties.Single().Difficulty, Is.EqualTo(hard));
                Assert.That(result.Difficulties.Single().Graph.Utilities.Single().Weight, Is.EqualTo(2f), "Hard copy.");
                Assert.That(report.Warnings, Has.None.Contains("By Difficulty"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hard);
            }
        }

        [Test]
        public void ByDifficulty_InputsFollowTheValueType()
        {
            UtilityDifficulty hard = Difficulty("Hard");
            try
            {
                var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
                var byDifficulty = Add<ByDifficultyNode>(graph);
                Assert.That(byDifficulty.GetOutputPortByName(TypedNode.OutputPort).TrySetDataType(typeof(int)), Is.True);
                byDifficulty.GetNodeOptionByName(ByDifficultyNode.OverridesOption).TrySetValue(new[] { hard });
                byDifficulty.SyncTypes();

                Assert.That(byDifficulty.PortFor(hard).DataType, Is.EqualTo(typeof(int)), "A port added later takes the picked type.");
                Assert.That(byDifficulty.GetInputPortByName(ByDifficultyNode.DefaultPort).DataType, Is.EqualTo(typeof(int)));
                Assert.That(byDifficulty.Subtitle, Is.EqualTo("Integer"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hard);
            }
        }

        [Test]
        public void ByDifficulty_WarnsWhenUnwiredOrListedTwice()
        {
            UtilityDifficulty hard = Difficulty("Hard");
            try
            {
                var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
                var byDifficulty = Add<ByDifficultyNode>(graph);
                byDifficulty.GetNodeOptionByName(ByDifficultyNode.OverridesOption).TrySetValue(new[] { hard, hard, null });

                var report = new CollectingReport();
                UtilityAIGraphCompiler.Compile(graph, report);
                Assert.That(report.Warnings, Has.Some.Contains("isn't wired into a setting"));
                Assert.That(report.Warnings, Has.Some.Contains("lists 'Hard' twice"));
                Assert.That(report.Warnings, Has.Some.Contains("empty entry"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hard);
            }
        }

        [Test]
        public void Subgraph_CompilesValuesThroughOutputsAndInputs()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<GenericUtilityNode>(graph);
            var outside = Add<TestValueNode>(graph);

            // Subgraph "Threat": Max(its input, an inner Value) → its output.
            ISubgraphNode subgraphNode = graph.CreateLocalSubgraphNode<UtilityAIGraph>("Threat", Vector2.zero);
            var subNode = (INode)subgraphNode;
            Graph subgraph = subgraphNode.GetSubgraph();
            IVariable input = subgraph.CreateVariable("Danger", typeof(ValueLink), null, VariableKind.Input);
            IVariable output = subgraph.CreateVariable("Threat", typeof(ValueLink), null, VariableKind.Output);
            INode inputNode = subgraph.AddVariableNode(input, Vector2.zero);
            INode outputNode = subgraph.AddVariableNode(output, Vector2.zero);
            var max = new MaxNode();
            subgraph.AddNode(max);
            var inner = new TestValueNode();
            subgraph.AddNode(inner);
            subgraph.Connect(inputNode.GetOutputPort(0), max.GetInputPortByName(OperationNode.InputsPort));
            subgraph.Connect(inner.GetOutputPortByName(TypedNode.OutputPort), max.GetInputPortByName(OperationNode.InputsPort));
            subgraph.Connect(max.GetOutputPortByName(TypedNode.OutputPort), outputNode.GetInputPort(0));

            graph.Connect(outside.GetOutputPortByName(TypedNode.OutputPort), subNode.GetInputPort(0));
            graph.Connect(subNode.GetOutputPort(0), utility.GetInputPortByName(UtilityNode.InputsPort));

            var report = new CollectingReport();
            UtilityInput compiled = UtilityAIGraphCompiler.Compile(graph, report).Utilities.Single().Inputs.Single();
            var operation = (ScoreOperation)compiled.Provider;
            Assert.That(operation.Kind, Is.EqualTo(ScoreOperationKind.Max));
            Assert.That(operation.Inputs.Select(i => i.NodeId), Is.EquivalentTo(new[] { outside.ID, inner.ID }),
                "The subgraph input resolves to the Value wired in outside.");
            Assert.That(report.Errors, Is.Empty);
        }

        [Test]
        public void UtilityName_TitlesNodeAndRuntimeUtility()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<GenericUtilityNode>(graph);
            utility.RefreshHeader();
            Assert.That(utility.Title, Is.EqualTo("Utility"), "Empty name falls back to the default title.");

            Assert.That(utility.SetName("  Flee: hurt "));
            utility.RefreshHeader();
            Assert.That(utility.Title, Is.EqualTo("Flee: hurt"));

            var result = UtilityAIGraphCompiler.Compile(graph, new CollectingReport());
            Utility compiled = result.Utilities.Single();
            Assert.That(compiled, Is.InstanceOf<GenericUtility>());
            Assert.That(compiled.Name, Is.EqualTo("Flee: hurt"));
        }

        [Test]
        public void CustomUtilityNode_UsesDefaultTitleUntilNamed()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<TestUtilityNode>(graph);
            Assert.That(utility.DisplayTitle, Is.EqualTo("Test Utility"));
            Assert.That(utility.SetName("Cautious"));
            Assert.That(utility.DisplayTitle, Is.EqualTo("Cautious"));
            Assert.That(UtilityAIGraphCompiler.Compile(graph, new CollectingReport()).Utilities.Single(), Is.InstanceOf<TestUtility>());
        }

        [Test]
        public void UtilityHeader_ShowsActionAndWeightWhenNotOne()
        {
            var graph = GraphDatabase.CreateGraph<UtilityAIGraph>(GraphPath);
            var utility = Add<TestUtilityNode>(graph);
            utility.RefreshHeader();
            Assert.That(utility.Subtitle, Is.EqualTo("no action"));

            var action = ScriptableObject.CreateInstance<UtilityActionId>();
            action.name = "Flee";
            utility.GetInputPortByName(UtilityNode.ActionPort).TrySetValue(action);
            utility.RefreshHeader();
            Assert.That(utility.Subtitle, Is.EqualTo("→ Flee"), "Weight 1 isn't shown.");

            utility.GetInputPortByName(UtilityNode.WeightPort).TrySetValue(0.2f);
            utility.RefreshHeader();
            Assert.That(utility.Subtitle, Is.EqualTo("→ Flee · ×0.2"));
            UnityEngine.Object.DestroyImmediate(action);
        }

        [TestCase(0f, 0f, 50f, 1f, "0–50 · rising")]
        [TestCase(0f, 1f, 50f, 0f, "0–50 · falling")]
        [TestCase(0f, 0.5f, 1f, 0.5f, "0–1 · flat")]
        public void CurveDescription_NamesRangeAndShape(float x0, float y0, float x1, float y1, string expected)
        {
            Assert.That(PointsResponseCurve.Linear(x0, y0, x1, y1).Describe(), Is.EqualTo(expected));
        }

        [Test]
        public void CurveDescription_FindsPeakAndDip()
        {
            var hump = new PointsResponseCurve(new Keyframe(0f, 0f), new Keyframe(25f, 1f), new Keyframe(50f, 0f));
            var dip = new PointsResponseCurve(new Keyframe(0f, 1f), new Keyframe(10f, 0f), new Keyframe(20f, 1f));
            Assert.That(hump.Describe(), Is.EqualTo("0–50 · peak at 25"));
            Assert.That(dip.Describe(), Is.EqualTo("0–20 · dip at 10"));
            Assert.That(new PointsResponseCurve().Describe(), Is.EqualTo("as is"));
        }
    }
}
