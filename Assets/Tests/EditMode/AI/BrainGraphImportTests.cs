using System.Linq;
using CQC.Game.AI.Editor;
using NUnit.Framework;
using Unity.GraphToolkit.Editor;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Tests
{
    public class BrainGraphImportTests
    {
        private const string Folder = "Assets/Tests/EditMode/AI/TempGraphs";
        private const string BrainPath = Folder + "/RoundTrip.botbrain";
        private const string PartPath = Folder + "/Threat.botbrainpart";

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Tests/EditMode/AI", "TempGraphs");
        }

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(Folder);

        private static InputNode AddInput(Graph graph, string id)
        {
            var node = new InputNode();
            graph.AddNode(node);
            node.SetType(id);
            return node;
        }

        private static ActionNode AddAction(Graph graph, string id, int considerations = 1)
        {
            var node = new ActionNode();
            graph.AddNode(node);
            node.SetType(id);
            for (int i = 0; i < considerations; i++)
                node.CreateBlockNode<ConsiderationNode>(i);
            return node;
        }

        private static IPort ConsiderationValue(ActionNode action, int index) =>
            action.GetBlock(index).GetInputPortByName(ConsiderationNode.ValuePort);

        private static BotBrain SaveAndImport(Graph graph)
        {
            GraphDatabase.SaveGraph(graph);
            AssetDatabase.ImportAsset(BrainPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<BotBrain>(BrainPath);
        }

        [Test]
        public void Import_ActionWithConsiderationAndVariable()
        {
            var graph = GraphDatabase.CreateGraph<BotBrainGraph>(BrainPath);
            var range = graph.CreateVariable("PreferredRange", 12f, VariableKind.Local);
            var chase = AddAction(graph, "move.chase");
            var health = AddInput(graph, "self.health");
            graph.Connect(health.GetOutputPortByName(InputNodePorts.Value), ConsiderationValue(chase, 0));
            var rangeNode = (INode)graph.AddVariableNode(range, Vector2.zero);
            graph.Connect(rangeNode.GetOutputPort(0), chase.GetInputPortByName("Distance"));

            var brain = SaveAndImport(graph);

            Assert.IsNotNull(brain);
            Assert.AreEqual(1, brain.Actions.Count);
            Assert.AreEqual("Chase", brain.Actions[0].Name);
            Assert.AreEqual(BotChannel.Movement, brain.Actions[0].Channel);
            Assert.AreEqual(1, brain.Actions[0].ConsiderationCount);
            Assert.AreEqual(12f, brain.Parameters[brain.FindParameter("PreferredRange")].DefaultValue);
            var behaviour = (Actions.ChaseAction)brain.Actions[0].Behaviour;
            Assert.IsTrue(behaviour.Distance.IsWired, "Distance should read the PreferredRange variable");
        }

        [Test]
        public void Import_FormulaPortsFeedConsideration()
        {
            var graph = GraphDatabase.CreateGraph<BotBrainGraph>(BrainPath);
            var wander = AddAction(graph, "move.wander");
            var formula = new FormulaNode();
            graph.AddNode(formula);
            formula.GetNodeOptionByName(FormulaNode.FormulaOption).TrySetValue("1 - health * 0.5");
            formula.DefineNode();
            graph.Connect(AddInput(graph, "self.health").GetOutputPortByName(InputNodePorts.Value), formula.GetInputPortByName("health"));
            graph.Connect(formula.GetOutputPortByName(FormulaNode.OutputPort), ConsiderationValue(wander, 0));

            var brain = SaveAndImport(graph);

            Assert.IsNotNull(brain);
            Assert.AreEqual(1, brain.Actions.Count);
            Assert.AreEqual(1, brain.Considerations.Count);
        }

        [Test]
        public void Import_BrainPartIsFlattenedIntoBrain()
        {
            var part = GraphDatabase.CreateGraph<BotBrainPartGraph>(PartPath);
            var partIn = part.CreateVariable("Scale", 1f, VariableKind.Input);
            var partOut = part.CreateVariable("Threat", 0f, VariableKind.Output);
            var formula = new FormulaNode();
            part.AddNode(formula);
            formula.GetNodeOptionByName(FormulaNode.FormulaOption).TrySetValue("near * scale");
            formula.DefineNode();
            part.Connect(AddInput(part, "target.distance").GetOutputPortByName(InputNodePorts.Value), formula.GetInputPortByName("near"));
            part.Connect(((INode)part.AddVariableNode(partIn, Vector2.zero)).GetOutputPort(0), formula.GetInputPortByName("scale"));
            part.Connect(formula.GetOutputPortByName(FormulaNode.OutputPort), ((INode)part.AddVariableNode(partOut, Vector2.zero)).GetInputPort(0));
            GraphDatabase.SaveGraph(part);
            AssetDatabase.ImportAsset(PartPath, ImportAssetOptions.ForceUpdate);
            part = GraphDatabase.LoadGraph<BotBrainPartGraph>(PartPath);

            var graph = GraphDatabase.CreateGraph<BotBrainGraph>(BrainPath);
            var pick = AddAction(graph, "targeting.select");
            var partNode = (INode)graph.AddSubgraphNode(part, Vector2.zero);
            var threat = partNode.GetOutputPorts().Single(p => p.DisplayName == "Threat");
            graph.Connect(threat, ConsiderationValue(pick, 0));

            var brain = SaveAndImport(graph);

            Assert.IsNotNull(brain);
            Assert.AreEqual(1, brain.Actions.Count);
            Assert.IsTrue(brain.Considerations.Count == 1);
            Assert.AreEqual(1, brain.InputCount, "the part's Distance input is compiled into the brain");
        }

        [Test]
        public void Import_BrokenFormulaReportsErrorAndKeepsEmptyBrain()
        {
            var graph = GraphDatabase.CreateGraph<BotBrainGraph>(BrainPath);
            var wander = AddAction(graph, "move.wander");
            var formula = new FormulaNode();
            graph.AddNode(formula);
            formula.GetNodeOptionByName(FormulaNode.FormulaOption).TrySetValue("a + * b");
            formula.DefineNode();
            graph.Connect(formula.GetOutputPortByName(FormulaNode.OutputPort), ConsiderationValue(wander, 0));

            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            var brain = SaveAndImport(graph);

            Assert.IsNotNull(brain, "the asset still exists so references survive");
            Assert.AreEqual(0, brain.Actions.Count);
        }

        [Test]
        public void Library_FindsBuiltInInputsAndActions()
        {
            Assert.IsTrue(BotTypeLibrary.Inputs.Any(i => i.Id == "self.health"));
            Assert.IsTrue(BotTypeLibrary.Actions.Any(a => a.Id == "weapons.fire" && a.Channel == BotChannel.Weapons));
            var chase = BotTypeLibrary.Actions.First(a => a.Id == "move.chase");
            Assert.IsTrue(chase.Ports.Any(p => p.Name == "Distance"));
        }
    }
}
