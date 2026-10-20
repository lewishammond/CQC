using System;
using System.Text;
using NUnit.Framework;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class UtilityBrainEvaluationTests
    {
        private UtilityTestGraph m_Graph;

        [SetUp]
        public void SetUp() => m_Graph = new UtilityTestGraph();

        [TearDown]
        public void TearDown() => m_Graph.Dispose();

        private UtilityBrain SingleBrain(out FakeValueProvider a, out FakeValueProvider b, float momentum = 0f,
            float minimumScore = 0.01f, FakePrecondition aCondition = null)
        {
            a = new FakeValueProvider(0.5f);
            b = new FakeValueProvider(0.5f);
            var conditions = aCondition != null ? new[] { new UtilityPreconditionEntry(aCondition) } : null;
            int ua = m_Graph.AddUtility(new GraphUtility("A", new[] { UtilityTestGraph.Input(a) }, conditions));
            int ub = m_Graph.AddUtility("B", UtilityTestGraph.Input(b));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { new BrainOption(ua), new BrainOption(ub) },
                momentum: momentum, minimumScore: minimumScore));
            return m_Graph.Build(out _).Brains[0];
        }

        [Test]
        public void HighestScoreWins()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b);
            a.Value = 0.3f;
            b.Value = 0.7f;
            brain.Set.EvaluateAll(0f, 0);

            Assert.That(brain.Current.OptionName, Is.EqualTo("B"));
            Assert.That(brain.Current.Score, Is.EqualTo(0.7f).Within(1e-5f));
            Assert.That(brain.Current.RunnerUpOption, Is.EqualTo(0));
            Assert.That(brain.Current.Margin, Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(brain.Current.Changed, Is.True);
        }

        [Test]
        public void FailedPrecondition_VetoesWithoutEvaluatingInputs()
        {
            var condition = new FakePrecondition(false);
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b, aCondition: condition);
            a.Value = 1f;
            b.Value = 0.2f;
            brain.Set.EvaluateAll(0f, 0);

            Assert.That(brain.Current.OptionName, Is.EqualTo("B"));
            Assert.That(a.Calls, Is.EqualTo(0), "Inputs are skipped once a precondition fails.");
            Assert.That(brain.Set.GetUtilityTrace(0).FailedPrecondition, Is.EqualTo(0));
        }

        [Test]
        public void Momentum_StopsFlipFlopOnSmallChanges()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b, momentum: 0.2f);
            a.Value = 0.6f;
            b.Value = 0.5f;
            brain.Set.EvaluateAll(0f, 0);
            Assert.That(brain.Current.OptionName, Is.EqualTo("A"));

            b.Value = 0.65f; // Beats A's raw 0.6 but not 0.6 x 1.2.
            brain.Set.EvaluateAll(0.1f, 1);
            Assert.That(brain.Current.OptionName, Is.EqualTo("A"));
            Assert.That(brain.Current.Changed, Is.False);
            Assert.That(brain.Trace.Option(0).MomentumApplied, Is.True);

            b.Value = 0.9f;
            brain.Set.EvaluateAll(0.2f, 2);
            Assert.That(brain.Current.OptionName, Is.EqualTo("B"));
        }

        [Test]
        public void BelowMinimumScore_NoWinner()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b, minimumScore: 0.5f);
            a.Value = 0.1f;
            b.Value = 0.2f;
            brain.Set.EvaluateAll(0f, 0);
            Assert.That(brain.Current.HasWinner, Is.False);
        }

        [Test]
        public void Trace_RecordsWhy()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b);
            a.Value = 0.9f;
            b.Value = 0.1f;
            brain.Set.EvaluateAll(0f, 0);

            UtilityScoreTrace trace = brain.Set.GetUtilityTrace(0);
            Assert.That(trace.InputCount, Is.EqualTo(1));
            Assert.That(trace.Inputs[0].Raw, Is.EqualTo(0.9f).Within(1e-5f));
            Assert.That(trace.Score, Is.EqualTo(0.9f).Within(1e-5f));

            var text = new StringBuilder();
            brain.Trace.AppendExplanation(text, brain);
            StringAssert.Contains("A (0.9) beat B", text.ToString());
        }

        [Test]
        public void SharedUtility_IsScoredOncePerTick()
        {
            var provider = new FakeValueProvider(0.5f);
            int shared = m_Graph.AddUtility("Shared", UtilityTestGraph.Input(provider));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { new BrainOption(shared) }));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Shoot"), new[]
            {
                new BrainOption(shared, new ScoreProgram(new[] { ScoreOp.Utility(shared), ScoreOp.Op(ScoreOpCode.Invert) })),
            }));
            UtilityBrainSet set = m_Graph.Build(out _);

            set.Tick(0f, 0);
            Assert.That(provider.Calls, Is.EqualTo(1));
            Assert.That(set.Brains[1].Trace.Option(0).ProgramScore, Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void SiblingRead_SeesPreviousSnapshot()
        {
            UtilityBrainId planId = m_Graph.Id("Plan");
            var attack = new FakeValueProvider(0.9f);
            int planAttack = m_Graph.AddUtility("Attack", UtilityTestGraph.Input(attack));
            var reader = new SiblingWinnerProvider { Sibling = planId, Option = 0 };
            int chase = m_Graph.AddUtility(new GraphUtility("Chase", new[] { new UtilityInput(reader, UtilityInputMode.Raw) }));

            // Movement first so evaluation order would matter if snapshots leaked.
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { new BrainOption(chase) }));
            m_Graph.Brains.Add(new BrainDefinition(planId, new[] { new BrainOption(planAttack) }));
            UtilityBrainSet set = m_Graph.Build(out _);

            set.Tick(0f, 0);
            Assert.That(set.Brains[0].Current.HasWinner, Is.False, "Plan had not published yet on the first tick.");
            set.Tick(0.1f, 1);
            Assert.That(set.Brains[0].Current.OptionName, Is.EqualTo("Chase"));
        }

        [Test]
        public void Tick_DoesNotAllocate()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out _, momentum: 0.1f);
            UtilityBrainSet set = brain.Set;
            for (int i = 0; i < 5; i++)
                set.Tick(i * 0.1f, i);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 5; i < 105; i++)
            {
                a.Value = (i % 10) * 0.1f;
                set.Tick(i * 0.1f, i);
            }
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }

        [Test]
        public void DecisionChanged_RaisedOnlyOnChange()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b);
            int raised = 0;
            brain.Set.DecisionChanged += _ => raised++;
            a.Value = 0.9f;
            brain.Set.EvaluateAll(0f, 0);
            brain.Set.EvaluateAll(0.1f, 1);
            b.Value = 1f;
            a.Value = 0.1f;
            brain.Set.EvaluateAll(0.2f, 2);
            Assert.That(raised, Is.EqualTo(2));
        }
    }
}
