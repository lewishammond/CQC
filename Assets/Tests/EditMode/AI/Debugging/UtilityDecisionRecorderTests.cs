using System;
using NUnit.Framework;
using CQC.Game.AI.Utility.Debugging;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Tests.Debugging
{
    public sealed class UtilityDecisionRecorderTests
    {
        private UtilityTestGraph m_Graph;
        private FakeValueProvider m_A;
        private UtilityBrainSet m_Set;

        [SetUp]
        public void SetUp()
        {
            m_Graph = new UtilityTestGraph();
            m_A = new FakeValueProvider(0.8f);
            int a = m_Graph.AddUtility("A", UtilityTestGraph.Input(m_A));
            int b = m_Graph.AddUtility("B", UtilityTestGraph.Input(new FakeValueProvider(0.5f)));
            m_Graph.Brains.Add(new BrainDefinition(m_Graph.Id("Move"), new[] { a, b }, momentum: 0f));
            m_Set = m_Graph.Build(out _);
        }

        [TearDown]
        public void TearDown() => m_Graph.Dispose();

        [Test]
        public void RecordsOnlyWhileAttached()
        {
            var recorder = new UtilityDecisionRecorder(m_Set, 8);
            m_Set.Tick(0f, 0);
            Assert.That(recorder.Histories[0].Count, Is.EqualTo(0));

            recorder.Attach();
            m_Set.Tick(0.1f, 1);
            recorder.Detach();
            m_Set.Tick(0.2f, 2);
            Assert.That(recorder.Histories[0].Count, Is.EqualTo(1));
        }

        [Test]
        public void RingBufferWrapsKeepingNewest()
        {
            var recorder = new UtilityDecisionRecorder(m_Set, 4);
            recorder.Attach();
            for (int i = 0; i < 10; i++)
                m_Set.Tick(i, i);

            BrainHistory history = recorder.Histories[0];
            Assert.That(history.Count, Is.EqualTo(4));
            Assert.That(history.Time(0), Is.EqualTo(6f));
            Assert.That(history.Time(3), Is.EqualTo(9f));
        }

        [Test]
        public void RecordsScoresInputsAndChanges()
        {
            var recorder = new UtilityDecisionRecorder(m_Set, 8);
            recorder.Attach();
            m_Set.Tick(0f, 0);
            m_A.Value = 0.1f;
            m_Set.Tick(1f, 1);

            BrainHistory history = recorder.Histories[0];
            Assert.That(history.Winner(0), Is.EqualTo(0));
            Assert.That(history.Winner(1), Is.EqualTo(1));
            Assert.That(history.Changed(1), Is.True);
            Assert.That(history.FinalScore(0, 0), Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(history.Inputs(1, 0)[0].Raw, Is.EqualTo(0.1f).Within(1e-5f));
        }

        [Test]
        public void RecordingDoesNotAllocate()
        {
            var recorder = new UtilityDecisionRecorder(m_Set, 16);
            recorder.Attach();
            for (int i = 0; i < 5; i++)
                m_Set.Tick(i, i);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 5; i < 100; i++)
                m_Set.Tick(i, i);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        }
    }
}
