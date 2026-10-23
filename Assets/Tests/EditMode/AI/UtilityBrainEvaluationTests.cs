using System;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine;
using CQC.Game.AI.Utility.Curves;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.AI.Utility.Scoring;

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
            IPrecondition[] requires = aCondition != null ? new IPrecondition[] { aCondition } : null;
            int ua = m_Graph.AddUtility("A", requires, UtilityTestGraph.Input(a));
            int ub = m_Graph.AddUtility("B", UtilityTestGraph.Input(b));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { ua, ub },
                momentum: momentum, minimumScore: minimumScore));
            return m_Graph.Build(out _).Brains[0];
        }

        [Test]
        public void CommitTime_KeepsWinnerUntilItPasses()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b);
            m_Graph.Utilities[0].SetTiming(1f, 0f);
            brain = m_Graph.Build(out _).Brains[0];
            a.Value = 0.6f;
            b.Value = 0.2f;
            brain.Set.EvaluateAll(0f, 0);
            Assert.That(brain.Current.OptionName, Is.EqualTo("A"));

            b.Value = 0.9f;
            brain.Set.EvaluateAll(0.5f, 1);
            Assert.That(brain.Current.OptionName, Is.EqualTo("A"), "Still inside the 1 s commit.");
            Assert.That(brain.Trace.Option(0).Committed, Is.True);

            brain.Set.EvaluateAll(1.1f, 2);
            Assert.That(brain.Current.OptionName, Is.EqualTo("B"));
        }

        [Test]
        public void CommitTime_EndsEarlyWhenScoreDropsToZero()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b);
            m_Graph.Utilities[0].SetTiming(10f, 0f);
            brain = m_Graph.Build(out _).Brains[0];
            a.Value = 0.6f;
            b.Value = 0.2f;
            brain.Set.EvaluateAll(0f, 0);

            a.Value = 0f;
            brain.Set.EvaluateAll(0.5f, 1);
            Assert.That(brain.Current.OptionName, Is.EqualTo("B"));
        }

        [Test]
        public void Cooldown_BlocksRecentWinner()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b);
            m_Graph.Utilities[0].SetTiming(0f, 2f);
            brain = m_Graph.Build(out _).Brains[0];
            a.Value = 0.6f;
            b.Value = 0.2f;
            brain.Set.EvaluateAll(0f, 0);
            Assert.That(brain.Current.OptionName, Is.EqualTo("A"));

            b.Value = 0.9f;
            brain.Set.EvaluateAll(1f, 1);
            Assert.That(brain.Current.OptionName, Is.EqualTo("B"), "A stops winning at t=1.");

            b.Value = 0.3f;
            brain.Set.EvaluateAll(2f, 2);
            Assert.That(brain.Current.OptionName, Is.EqualTo("B"), "A is cooling down until t=3.");
            Assert.That(brain.Trace.Option(0).OnCooldown, Is.True);

            brain.Set.EvaluateAll(3.1f, 3);
            Assert.That(brain.Current.OptionName, Is.EqualTo("A"));
        }

        private UtilityBrain VarietyBrain(float variety, params FakeValueProvider[] values)
        {
            var options = new int[values.Length];
            for (int i = 0; i < values.Length; i++)
                options[i] = m_Graph.AddUtility(((char)('A' + i)).ToString(), UtilityTestGraph.Input(values[i]));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), options, momentum: 0f, variety: variety));
            return m_Graph.Build(out _).Brains[0];
        }

        [Test]
        public void Variety_PicksAmongCloseOptionsOnly()
        {
            var a = new FakeValueProvider(0.6f);
            var b = new FakeValueProvider(0.5f);
            var c = new FakeValueProvider(0.1f);
            UtilityBrain brain = VarietyBrain(0.3f, a, b, c);

            int picksA = 0, picksB = 0;
            for (int i = 0; i < 100; i++)
            {
                a.Value = 0.6f; b.Value = 0.5f; c.Value = 0.1f;
                brain.Set.EvaluateAll(i, i * 2);
                if (brain.Current.Option == 0) picksA++;
                if (brain.Current.Option == 1) picksB++;
                Assert.That(brain.Current.Option, Is.Not.EqualTo(2), "C is far below the best.");

                a.Value = b.Value = c.Value = 0f; // No winner, so the next pick is a fresh one.
                brain.Set.EvaluateAll(i + 0.5f, i * 2 + 1);
            }
            Assert.That(picksA, Is.GreaterThan(10));
            Assert.That(picksB, Is.GreaterThan(10));
        }

        [Test]
        public void Variety_KeepsCurrentWinnerWhileItIsClose()
        {
            var a = new FakeValueProvider(0.6f);
            var b = new FakeValueProvider(0.55f);
            UtilityBrain brain = VarietyBrain(0.3f, a, b);
            brain.Set.EvaluateAll(0f, 0);
            int first = brain.Current.Option;
            for (int i = 1; i < 20; i++)
            {
                brain.Set.EvaluateAll(i, i);
                Assert.That(brain.Current.Option, Is.EqualTo(first));
            }
        }

        [Test]
        public void Variety_ZeroAlwaysPicksBest()
        {
            var a = new FakeValueProvider(0.6f);
            var b = new FakeValueProvider(0.59f);
            UtilityBrain brain = VarietyBrain(0f, a, b);
            for (int i = 0; i < 20; i++)
            {
                brain.Set.EvaluateAll(i, i);
                Assert.That(brain.Current.Option, Is.EqualTo(0));
            }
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
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { shared }));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Shoot"), new[] { shared }));
            UtilityBrainSet set = m_Graph.Build(out _);

            set.Tick(0f, 0);
            Assert.That(provider.Calls, Is.EqualTo(1));
            Assert.That(set.Brains[1].Trace.Option(0).UtilityScore, Is.EqualTo(0.5f).Within(1e-5f));
        }

        [Test]
        public void SiblingRead_SeesPreviousSnapshot()
        {
            UtilityBrainId planId = m_Graph.Id("Plan");
            var attack = new FakeValueProvider(0.9f);
            int planAttack = m_Graph.AddUtility("Attack", UtilityTestGraph.Input(attack));
            var reader = new SiblingWinnerProvider { Sibling = planId, Option = 0 };
            int chase = m_Graph.AddUtility("Chase", UtilityTestGraph.Input(reader));

            // Movement first so evaluation order would matter if snapshots leaked.
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { chase }));
            m_Graph.Brains.Add(new BrainDefinition(planId, new[] { planAttack }));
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

        [Test]
        public void Inputs_AreMultipliedWithCompensation()
        {
            int both = m_Graph.AddUtility("Both", UtilityTestGraph.Input(new FakeValueProvider(0.5f)),
                UtilityTestGraph.Input(new FakeValueProvider(0.5f)));
            int vetoed = m_Graph.AddUtility("Vetoed", UtilityTestGraph.Input(new FakeValueProvider(1f)),
                UtilityTestGraph.Input(new FakeValueProvider(0f)));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { both, vetoed }));
            UtilityBrainSet set = m_Graph.Build(out _);
            set.EvaluateAll(0f, 0);

            // 0.25 raw product, compensated for two inputs: 0.25 + 0.75 * 0.5 * 0.25.
            Assert.That(set.GetLastUtilityScore(both), Is.EqualTo(0.34375f).Within(1e-5f));
            Assert.That(set.GetLastUtilityScore(vetoed), Is.EqualTo(0f));
        }

        [Test]
        public void Curve_MapsRawValueToScore()
        {
            // Speed 30 on a 0..40 curve from 1 down to 0: the faster, the less it wants to shoot.
            var curve = PointsResponseCurve.Linear(0f, 1f, 40f, 0f);
            int shoot = m_Graph.AddUtility("Shoot", new UtilityInput(new FakeValueProvider(30f), curve));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Shoot"), new[] { shoot }));
            UtilityBrainSet set = m_Graph.Build(out _);
            set.EvaluateAll(0f, 0);

            Assert.That(set.GetLastUtilityScore(shoot), Is.EqualTo(0.25f).Within(1e-5f));
            Assert.That(set.GetUtilityTrace(shoot).Inputs[0].Raw, Is.EqualTo(30f));
        }

        [Test]
        public void NoCurve_UsesRawValue_AssertsAndClampsOutOfRange()
        {
            LogAssert.Expect(LogType.Assert, new Regex("FakeValueProvider value \\(no curve\\) is 7, outside 0..1"));
            int pure = m_Graph.AddUtility("Pure", new UtilityInput(new FakeValueProvider(0.4f)));
            int over = m_Graph.AddUtility("Over", new UtilityInput(new FakeValueProvider(7f)));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { pure, over }));
            UtilityBrainSet set = m_Graph.Build(out _);
            set.EvaluateAll(0f, 0);

            Assert.That(set.GetLastUtilityScore(pure), Is.EqualTo(0.4f).Within(1e-5f));
            Assert.That(set.GetLastUtilityScore(over), Is.EqualTo(1f));
        }

        [Test]
        public void Decision_CarriesWinnersAction_SharedAcrossUtilities()
        {
            var flee = ScriptableObject.CreateInstance<UtilityActionId>();
            try
            {
                var hurt = new TestUtility();
                hurt.Configure("Flee: hurt", new[] { UtilityTestGraph.Input(new FakeValueProvider(0.3f)) }, null, 1f, flee);
                var outnumbered = new TestUtility();
                outnumbered.Configure("Flee: outnumbered", new[] { UtilityTestGraph.Input(new FakeValueProvider(0.9f)) }, null, 1f, flee);
                int a = m_Graph.AddUtility(hurt);
                int b = m_Graph.AddUtility(outnumbered);
                m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { a, b }));
                UtilityBrainSet set = m_Graph.Build(out _);
                set.EvaluateAll(0f, 0);

                UtilityBrain brain = set.Brains[0];
                Assert.That(brain.Current.Utility, Is.EqualTo(b));
                Assert.That(brain.Current.Action, Is.SameAs(flee));
                Assert.That(brain.CurrentAction, Is.SameAs(flee));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(flee);
            }
        }

        [Test]
        public void NoWinner_HasNoAction()
        {
            UtilityBrain brain = SingleBrain(out FakeValueProvider a, out FakeValueProvider b);
            a.Value = 0f;
            b.Value = 0f;
            brain.Set.EvaluateAll(0f, 0);
            Assert.That(brain.CurrentAction, Is.Null);
        }

        [Test]
        public void Weight_ScalesFinalScore()
        {
            var utility = new TestUtility();
            utility.Configure("Fallback", new[] { UtilityTestGraph.Input(new FakeValueProvider(0.5f)) }, null, 0.4f);
            int fallback = m_Graph.AddUtility(utility);
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { fallback }));
            UtilityBrainSet set = m_Graph.Build(out _);
            set.EvaluateAll(0f, 0);
            Assert.That(set.GetLastUtilityScore(fallback), Is.EqualTo(0.2f).Within(1e-5f));
        }

        [Test]
        public void WeightAboveOne_LiftsScoreAboveOne()
        {
            var utility = new TestUtility();
            utility.Configure("Heavy", new[] { UtilityTestGraph.Input(new FakeValueProvider(0.8f)) }, null, 2f);
            int heavy = m_Graph.AddUtility(utility);
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { heavy }));
            UtilityBrainSet set = m_Graph.Build(out _);
            set.EvaluateAll(0f, 0);
            Assert.That(set.GetLastUtilityScore(heavy), Is.EqualTo(1.6f).Within(1e-5f));
        }

        [Test]
        public void NegativeWeight_AssertsAndBecomesZero()
        {
            LogAssert.Expect(LogType.Assert, new Regex("Broken weight is -1"));
            var utility = new TestUtility();
            utility.Configure("Broken", null, null, -1f);
            Assert.That(utility.Weight, Is.EqualTo(0f));
        }

        [Test]
        public void CombineOutOfRange_AssertsAndClamps()
        {
            LogAssert.Expect(LogType.Assert, new Regex("Over Combine result is 3"));
            var over = new OverflowingUtility();
            over.Configure("Over", null, null);
            int index = m_Graph.AddUtility(over);
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { index }));
            UtilityBrainSet set = m_Graph.Build(out _);
            set.EvaluateAll(0f, 0);
            Assert.That(set.GetLastUtilityScore(index), Is.EqualTo(1f));
        }

        [Test]
        public void UtilityClass_CanOverrideGateAndCombine()
        {
            var averaging = new AveragingUtility();
            averaging.Configure("Avg", new[]
            {
                UtilityTestGraph.Input(new FakeValueProvider(1f)), UtilityTestGraph.Input(new FakeValueProvider(0f)),
            }, null);
            int index = m_Graph.AddUtility(averaging);
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { index }));
            UtilityBrainSet set = m_Graph.Build(out _);

            set.EvaluateAll(0f, 0);
            Assert.That(set.GetLastUtilityScore(index), Is.EqualTo(0.5f).Within(1e-5f));

            averaging.Allowed = false;
            set.EvaluateAll(0.1f, 1);
            Assert.That(set.GetLastUtilityScore(index), Is.EqualTo(0f));
            Assert.That(set.GetUtilityTrace(index).FailedPrecondition, Is.EqualTo(0), "Requires.Count marks CanRun.");
        }

        [Test]
        public void Combine_LooksUpInputsByType()
        {
            var typed = new TypedUtility();
            typed.Configure("Typed", new[]
            {
                UtilityTestGraph.Input(new FakeValueProvider(0.9f)), UtilityTestGraph.Input(new OtherValueProvider { Value = 0.3f }),
            }, null);
            int index = m_Graph.AddUtility(typed);
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { index }));
            UtilityBrainSet set = m_Graph.Build(out _);
            set.EvaluateAll(0f, 0);

            Assert.That(set.GetLastUtilityScore(index), Is.EqualTo(0.3f).Within(1e-5f));
            Assert.That(typed.SeenRaw, Is.EqualTo(0.3f).Within(1e-5f));
        }
    }
}
