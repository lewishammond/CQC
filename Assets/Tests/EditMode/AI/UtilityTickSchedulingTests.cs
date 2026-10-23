using NUnit.Framework;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class UtilityTickSchedulingTests
    {
        private UtilityTestGraph m_Graph;
        private UtilityBrainId m_FastId;
        private UtilityBrainId m_SlowId;

        [SetUp]
        public void SetUp()
        {
            m_Graph = new UtilityTestGraph();
            m_FastId = m_Graph.Id("Shoot");
            m_SlowId = m_Graph.Id("Plan");
            int utility = m_Graph.AddUtility("Idle");
            m_Graph.Brains.Add(new BrainDefinition(m_FastId, new[] { utility }, tickInterval: 0f));
            m_Graph.Brains.Add(new BrainDefinition(m_SlowId, new[] { utility }, tickInterval: 0.5f));
        }

        [TearDown]
        public void TearDown() => m_Graph.Dispose();

        [Test]
        public void EachBrainKeepsItsOwnInterval()
        {
            UtilityBrainSet set = m_Graph.Build(out _, new UtilitySchedule { OffsetMode = TickOffsetMode.None });
            set.Start(0f);

            Assert.That(set.Tick(0f, 0), Is.EqualTo(2));
            Assert.That(set.Tick(0.1f, 1), Is.EqualTo(1), "Only the every-frame brain is due.");
            Assert.That(set.Tick(0.5f, 5), Is.EqualTo(2));
        }

        [Test]
        public void AgentOverridesAndScaleChangeInterval()
        {
            var schedule = new UtilitySchedule { OffsetMode = TickOffsetMode.None, TickRateScale = 2f };
            schedule.Overrides.Add(new BrainTickOverride { Brain = m_SlowId, Interval = 0.25f });
            UtilityBrainSet set = m_Graph.Build(out _, schedule);

            Assert.That(set.GetBrain(m_SlowId).Interval, Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(set.GetBrain(m_FastId).Interval, Is.EqualTo(0f));
        }

        [Test]
        public void FixedSeed_GivesReproducibleOffsets()
        {
            var schedule = new UtilitySchedule { OffsetMode = TickOffsetMode.Fixed, FixedSeed = 42 };
            UtilityBrainSet first = m_Graph.Build(out _, schedule);
            UtilityBrainSet second = m_Graph.Build(out _, schedule);
            first.Start(10f);
            second.Start(10f);

            float offset = first.GetBrain(m_SlowId).NextTickTime;
            Assert.That(second.GetBrain(m_SlowId).NextTickTime, Is.EqualTo(offset));
            Assert.That(offset, Is.InRange(10f, 10.5f));
        }

        [Test]
        public void TimeBasedOffsets_StayWithinOneInterval()
        {
            for (int salt = 0; salt < 20; salt++)
            {
                var asset = UnityEngine.ScriptableObject.CreateInstance<UtilityGraphAsset>();
                asset.SetContent(m_Graph.Utilities, m_Graph.Brains);
                var set = new UtilityBrainSet(asset, new FakeAgent(), new UtilitySchedule(), salt);
                set.Start(3f);
                Assert.That(set.GetBrain(m_SlowId).NextTickTime, Is.InRange(3f, 3.5f));
                Assert.That(set.GetBrain(m_FastId).NextTickTime, Is.EqualTo(3f));
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void FallingBehind_ResyncsInsteadOfBursting()
        {
            UtilityBrainSet set = m_Graph.Build(out _, new UtilitySchedule { OffsetMode = TickOffsetMode.None });
            set.Start(0f);
            set.Tick(0f, 0);
            set.Tick(3f, 1); // A long hitch.
            Assert.That(set.GetBrain(m_SlowId).NextTickTime, Is.EqualTo(3.5f).Within(1e-5f));
        }
    }
}
