using System.Collections.Generic;
using NUnit.Framework;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class UtilityGraphLayeringTests
    {
        private readonly List<Object> m_Created = new();
        private UtilityBrainId m_Move;
        private UtilityBrainId m_Plan;

        [SetUp]
        public void SetUp()
        {
            m_Move = Id("Move");
            m_Plan = Id("Plan");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
                Object.DestroyImmediate(created);
            m_Created.Clear();
        }

        [Test]
        public void AddLayer_AppendsUtilitiesAndOffsetsOptions()
        {
            UtilityGraphAsset core = Graph(2, new BrainDefinition(m_Move, new[] { 0, 1 }, momentum: 0.3f));
            UtilityGraphAsset layer = Graph(1, new BrainDefinition(m_Move, new[] { 0 }, momentum: 0.9f));

            Merge(core, layer, out List<Utility> utilities, out List<BrainDefinition> brains);

            Assert.That(utilities.Count, Is.EqualTo(3));
            Assert.That(brains.Count, Is.EqualTo(1));
            Assert.That(brains[0].Options, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(brains[0].Momentum, Is.EqualTo(0.3f), "The core brain's settings win.");
        }

        [Test]
        public void ReplaceLayer_DropsCoreOptions()
        {
            UtilityGraphAsset core = Graph(2, new BrainDefinition(m_Move, new[] { 0, 1 }));
            UtilityGraphAsset layer = Graph(1, new BrainDefinition(m_Move, new[] { 0 }, layerMerge: BrainMergeMode.Replace));

            Merge(core, layer, out _, out List<BrainDefinition> brains);

            Assert.That(brains[0].Options, Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void LayerOnlyBrain_IsAddedWhole()
        {
            UtilityGraphAsset core = Graph(1, new BrainDefinition(m_Move, new[] { 0 }));
            UtilityGraphAsset layer = Graph(2, new BrainDefinition(m_Plan, new[] { 1 }, tickInterval: 0.5f));

            Merge(core, layer, out _, out List<BrainDefinition> brains);

            Assert.That(brains.Count, Is.EqualTo(2));
            Assert.That(brains[1].Id, Is.SameAs(m_Plan));
            Assert.That(brains[1].Options, Is.EqualTo(new[] { 2 }));
            Assert.That(brains[1].TickInterval, Is.EqualTo(0.5f));
        }

        [Test]
        public void NoLayer_IsTheCoreGraph()
        {
            UtilityGraphAsset core = Graph(2, new BrainDefinition(m_Move, new[] { 0, 1 }));

            Merge(core, null, out List<Utility> utilities, out List<BrainDefinition> brains);

            Assert.That(utilities.Count, Is.EqualTo(2));
            Assert.That(brains[0].Options, Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void BrainSet_LayerOptionCanWin()
        {
            var core = ScriptableObject.CreateInstance<UtilityGraphAsset>();
            var layer = ScriptableObject.CreateInstance<UtilityGraphAsset>();
            m_Created.Add(core);
            m_Created.Add(layer);
            core.SetContent(new[] { Scored("Fight", 0.4f) }, new[] { new BrainDefinition(m_Move, new[] { 0 }) });
            layer.SetContent(new[] { Scored("Grab Flag", 0.9f) }, new[] { new BrainDefinition(m_Move, new[] { 0 }) });

            var agent = new FakeAgent();
            agent.Set = new UtilityBrainSet(core, layer, agent, new UtilitySchedule { OffsetMode = TickOffsetMode.None });
            agent.Set.EvaluateAll(0f, 0);

            UtilityBrain brain = agent.Set.GetBrain(m_Move);
            Assert.That(agent.Set.UtilityCount, Is.EqualTo(2));
            Assert.That(agent.Set.GetUtility(brain.Current.Utility).Name, Is.EqualTo("Grab Flag"));
            Assert.That(agent.Set.GetUtilitySource(1), Is.SameAs(layer));
        }

        private static Utility Scored(string name, float value)
        {
            var utility = new TestUtility();
            utility.Configure(name, new[] { UtilityTestGraph.Input(new FakeValueProvider(value)) }, null);
            return utility;
        }

        private UtilityGraphAsset Graph(int utilityCount, params BrainDefinition[] brains)
        {
            var asset = ScriptableObject.CreateInstance<UtilityGraphAsset>();
            m_Created.Add(asset);
            var utilities = new List<Utility>();
            for (int i = 0; i < utilityCount; i++)
                utilities.Add(Scored("U" + i, 0.5f));
            asset.SetContent(utilities, brains);
            return asset;
        }

        private static void Merge(UtilityGraphAsset core, UtilityGraphAsset layer, out List<Utility> utilities,
            out List<BrainDefinition> brains)
        {
            utilities = new List<Utility>();
            brains = new List<BrainDefinition>();
            UtilityGraphLayering.Merge(core, layer, null, utilities, brains);
        }

        private UtilityBrainId Id(string name)
        {
            var id = ScriptableObject.CreateInstance<UtilityBrainId>();
            id.name = name;
            m_Created.Add(id);
            return id;
        }
    }
}
