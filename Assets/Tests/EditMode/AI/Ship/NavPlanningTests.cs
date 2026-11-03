using CQC.Game.AI.Ship.Navigation;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;

namespace CQC.Game.AI.Ship.Tests
{
    public sealed class NavPlanningTests
    {
        private const int k_Size = 40;
        private const float k_Cell = 1f;

        private NativeArray<byte> m_Solid;
        private NativeArray<float> m_Clearance;
        private NativeList<float2> m_Path;

        [SetUp]
        public void SetUp()
        {
            m_Solid = new NativeArray<byte>(k_Size * k_Size, Allocator.Persistent);
            m_Clearance = new NativeArray<float>(k_Size * k_Size, Allocator.Persistent);
            m_Path = new NativeList<float2>(16, Allocator.Persistent);
        }

        [TearDown]
        public void TearDown()
        {
            m_Solid.Dispose();
            m_Clearance.Dispose();
            m_Path.Dispose();
        }

        [Test]
        public void Clearance_GrowsAwayFromWalls()
        {
            Wall(x: 20, gapFrom: -1, gapTo: -1);
            NavGridView grid = Build();

            Assert.That(grid.ClearanceAt(new float2(20.5f, 5.5f)), Is.EqualTo(0f));
            Assert.That(grid.ClearanceAt(new float2(25.5f, 5.5f)), Is.EqualTo(4.5f).Within(0.01f));
            Assert.That(grid.ClearanceAt(new float2(22.5f, 5.5f)), Is.LessThan(grid.ClearanceAt(new float2(26.5f, 5.5f))));
        }

        [Test]
        public void Path_ThreadsGapWideEnoughForTheHull()
        {
            Wall(x: 20, gapFrom: 18, gapTo: 22); // 5 cells wide
            NavGridView grid = Build();

            NavPlanning.Plan(grid, new float2(5f, 5f), new float2(35f, 5f), required: 1.5f, graceDistance: 0f, m_Path);

            Assert.That(m_Path.Length, Is.GreaterThan(0));
            Assert.That(m_Path[m_Path.Length - 1], Is.EqualTo(new float2(35f, 5f)));
            Assert.That(PassesThroughGap(18f, 23f), Is.True, "The path should go through the gap.");
            AssertSegmentsClear(grid, new float2(5f, 5f), 1.5f);
        }

        [Test]
        public void Path_RefusesGapNarrowerThanTheHull()
        {
            Wall(x: 20, gapFrom: 19, gapTo: 19); // 1 cell: clearance far below 1.5
            NavGridView grid = Build();

            NavPlanning.Plan(grid, new float2(5f, 5f), new float2(35f, 5f), required: 1.5f, graceDistance: 0f, m_Path);

            Assert.That(m_Path.Length, Is.GreaterThan(0), "It still gets as close as it can.");
            Assert.That(m_Path[m_Path.Length - 1].x, Is.LessThan(20f), "It must not squeeze through.");
        }

        [Test]
        public void Path_IsPulledTightOnOpenGround()
        {
            NavGridView grid = Build();

            NavPlanning.Plan(grid, new float2(5f, 5f), new float2(35f, 30f), required: 1.5f, graceDistance: 0f, m_Path);

            Assert.That(m_Path.Length, Is.EqualTo(1), "Open space is one straight leg.");
        }

        private NavGridView Build()
        {
            NavPlanning.BuildClearance(m_Solid, k_Size, k_Size, k_Cell, m_Clearance);
            return new NavGridView(float2.zero, k_Cell, k_Size, k_Size, m_Clearance);
        }

        private void Wall(int x, int gapFrom, int gapTo)
        {
            for (int y = 0; y < k_Size; y++)
            {
                if (y >= gapFrom && y <= gapTo)
                    continue;
                m_Solid[y * k_Size + x] = 1;
            }
        }

        private bool PassesThroughGap(float yMin, float yMax)
        {
            float2 previous = new(5f, 5f);
            for (int i = 0; i < m_Path.Length; i++)
            {
                float2 next = m_Path[i];
                if ((previous.x - 20.5f) * (next.x - 20.5f) <= 0f)
                {
                    float t = (20.5f - previous.x) / (next.x - previous.x);
                    float y = math.lerp(previous.y, next.y, t);
                    return y >= yMin && y <= yMax;
                }
                previous = next;
            }
            return false;
        }

        private void AssertSegmentsClear(NavGridView grid, float2 start, float required)
        {
            float2 previous = start;
            for (int i = 0; i < m_Path.Length; i++)
            {
                Assert.That(grid.SegmentClear(previous, m_Path[i], required * 0.99f), Is.True, $"Leg {i} clips a wall.");
                previous = m_Path[i];
            }
        }
    }
}
