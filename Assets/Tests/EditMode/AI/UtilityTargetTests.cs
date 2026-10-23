using NUnit.Framework;
using UnityEngine;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class UtilityTargetTests
    {
        private UtilityTestGraph m_Graph;
        private FakeTargetSource m_Source;
        private TargetScoreProvider m_Scores;
        private ScriptableObject m_Near, m_Far;

        [SetUp]
        public void SetUp()
        {
            m_Graph = new UtilityTestGraph();
            m_Source = new FakeTargetSource();
            m_Scores = new TargetScoreProvider();
            m_Near = ScriptableObject.CreateInstance<UtilityActionId>();
            m_Near.name = "Near";
            m_Far = ScriptableObject.CreateInstance<UtilityActionId>();
            m_Far.name = "Far";
        }

        [TearDown]
        public void TearDown()
        {
            m_Graph.Dispose();
            Object.DestroyImmediate(m_Near);
            Object.DestroyImmediate(m_Far);
        }

        private UtilityBrain Build(float idleWeight = 0.1f, IPrecondition[] requires = null)
        {
            int attack = m_Graph.AddUtility("Attack", requires, UtilityTestGraph.Input(m_Scores));
            m_Graph.Utilities[attack].SetTargets(m_Source);
            var idle = new TestUtility();
            idle.Configure("Idle", null, null, idleWeight);
            int idleIndex = m_Graph.AddUtility(idle);
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { attack, idleIndex }, momentum: 0f));
            return m_Graph.Build(out _).Brains[0];
        }

        [Test]
        public void TargetPrecondition_SkipsFailingTargets()
        {
            m_Source.Targets.Add(m_Far);
            m_Source.Targets.Add(m_Near);
            m_Scores.Scores[m_Far] = 0.3f;
            m_Scores.Scores[m_Near] = 0.8f;
            var allowed = new AllowedTargetPrecondition();
            allowed.Allowed.Add((UtilityActionId)m_Far);
            UtilityBrain brain = Build(requires: new IPrecondition[] { allowed });
            brain.Set.EvaluateAll(0f, 0);

            Assert.That(brain.Current.Target, Is.EqualTo(m_Far), "Near scores higher but fails its precondition.");
            Assert.That(brain.Current.Score, Is.EqualTo(0.3f).Within(1e-5f));
        }

        [Test]
        public void TargetNodes_WithoutTarget_ScoreZeroAndFail()
        {
            m_Scores.Scores[m_Near] = 0.8f;
            UtilityBrain brain = Build();
            Assert.That(brain.Target, Is.Null);
            Assert.That(m_Scores.GetValue(brain), Is.EqualTo(0f));
            Assert.That(new AllowedTargetPrecondition().IsMet(brain), Is.False);
        }

        [Test]
        public void ForEach_PicksBestTarget()
        {
            m_Source.Targets.Add(m_Far);
            m_Source.Targets.Add(m_Near);
            m_Scores.Scores[m_Far] = 0.3f;
            m_Scores.Scores[m_Near] = 0.8f;
            UtilityBrain brain = Build();
            brain.Set.EvaluateAll(0f, 0);

            Assert.That(brain.Current.OptionName, Is.EqualTo("Attack"));
            Assert.That(brain.Current.Target, Is.EqualTo(m_Near));
            Assert.That(brain.Current.Score, Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(brain.Target, Is.EqualTo(m_Near), "Outside scoring, Target is the winner's target.");
            Assert.That(brain.Set.GetUtilityTrace(0).TargetCount, Is.EqualTo(2));
            Assert.That(brain.Set.GetUtilityTrace(0).Input(0).Score, Is.EqualTo(0.8f).Within(1e-5f), "Trace is the best target's.");
        }

        [Test]
        public void ForEach_WithNoTargets_ScoresZero()
        {
            UtilityBrain brain = Build();
            brain.Set.EvaluateAll(0f, 0);

            Assert.That(brain.Current.OptionName, Is.EqualTo("Idle"));
            Assert.That(brain.Current.Target, Is.Null);
            Assert.That(brain.Set.GetUtilityTrace(0).TargetCount, Is.EqualTo(0));
        }

        [Test]
        public void ForEach_FollowsTargetScoresAcrossTicks()
        {
            m_Source.Targets.Add(m_Far);
            m_Source.Targets.Add(m_Near);
            m_Scores.Scores[m_Far] = 0.3f;
            m_Scores.Scores[m_Near] = 0.8f;
            UtilityBrain brain = Build();
            brain.Set.EvaluateAll(0f, 0);

            m_Scores.Scores[m_Far] = 0.9f;
            brain.Set.EvaluateAll(1f, 1);
            Assert.That(brain.Current.Target, Is.EqualTo(m_Far));
        }
    }
}
