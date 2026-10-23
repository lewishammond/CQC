using NUnit.Framework;
using UnityEngine;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class UtilityDifficultyTests
    {
        private UtilityTestGraph m_Graph;
        private UtilityDifficulty m_Hard, m_Easy;
        private UtilityGraphAsset m_Asset;

        [SetUp]
        public void SetUp()
        {
            m_Graph = new UtilityTestGraph();
            m_Hard = ScriptableObject.CreateInstance<UtilityDifficulty>();
            m_Hard.name = "Hard";
            m_Easy = ScriptableObject.CreateInstance<UtilityDifficulty>();
            m_Easy.name = "Easy";

            // Default: Attack ×0.2 loses to Idle ×0.5. Hard: Attack ×1 wins.
            var brain = new BrainDefinition(m_Graph.Id("Move"), new[] { 0, 1 }, momentum: 0f);
            m_Asset = ScriptableObject.CreateInstance<UtilityGraphAsset>();
            m_Asset.SetContent(new[] { Make("Attack", 0.2f), Make("Idle", 0.5f) }, new[] { brain });
            m_Asset.AddDifficulty(m_Hard, new[] { Make("Attack", 1f), Make("Idle", 0.5f) }, new[] { brain });
        }

        [TearDown]
        public void TearDown()
        {
            m_Graph.Dispose();
            Object.DestroyImmediate(m_Asset);
            Object.DestroyImmediate(m_Hard);
            Object.DestroyImmediate(m_Easy);
        }

        private static Utility Make(string name, float weight)
        {
            var utility = new TestUtility();
            utility.Configure(name, null, null, weight);
            return utility;
        }

        private UtilityBrainSet Build(UtilityDifficulty difficulty)
        {
            var agent = new FakeAgent { Difficulty = difficulty };
            agent.Set = new UtilityBrainSet(m_Asset, agent, new UtilitySchedule { OffsetMode = TickOffsetMode.None });
            return agent.Set;
        }

        [Test]
        public void AgentDifficulty_PicksThatCopyOfTheGraph()
        {
            UtilityBrainSet set = Build(m_Hard);
            set.EvaluateAll(0f, 0);
            Assert.That(set.Difficulty, Is.EqualTo(m_Hard));
            Assert.That(set.Brains[0].Current.OptionName, Is.EqualTo("Attack"));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoOrUnlistedDifficulty_UsesDefault(bool easy)
        {
            UtilityBrainSet set = Build(easy ? m_Easy : null);
            set.EvaluateAll(0f, 0);
            Assert.That(set.Brains[0].Current.OptionName, Is.EqualTo("Idle"));
        }

        [Test]
        public void SetDifficulty_SwitchesDuringPlayWithoutRestarting()
        {
            UtilityBrainSet set = Build(null);
            UtilityBrain brain = set.Brains[0];
            set.EvaluateAll(0f, 0);
            Assert.That(brain.Current.OptionName, Is.EqualTo("Idle"));

            set.SetDifficulty(m_Hard);
            set.EvaluateAll(1f, 1);
            Assert.That(set.Brains[0], Is.SameAs(brain), "Same brain, so its history carries on.");
            Assert.That(brain.Current.OptionName, Is.EqualTo("Attack"));
            Assert.That(brain.Current.Changed, Is.True);
        }
    }
}
