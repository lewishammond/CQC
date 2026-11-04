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

        [Test]
        public void Path_GoesRoundAWallLongerThanTheOldSearchCap()
        {
            // 200 x 200 like a real arena: the gap is at the far end of a wall nearly as tall as the grid.
            const int size = 200;
            var solid = new NativeArray<byte>(size * size, Allocator.TempJob);
            var clearance = new NativeArray<float>(size * size, Allocator.TempJob);
            var path = new NativeList<float2>(16, Allocator.TempJob);
            for (int y = 0; y < size - 8; y++)
                solid[y * size + 100] = NavCell.Hard;
            NavPlanning.BuildClearance(solid, size, size, k_Cell, clearance);
            var grid = new NavGridView(float2.zero, k_Cell, size, size, clearance);

            NavPlanning.Plan(grid, new float2(60f, 5f), new float2(140f, 5f), required: 1.5f, graceDistance: 0f, path);

            Assert.That(path.Length, Is.GreaterThan(0));
            Assert.That(path[path.Length - 1], Is.EqualTo(new float2(140f, 5f)), "It should reach the goal through the far gap.");
            solid.Dispose();
            clearance.Dispose();
            path.Dispose();
        }

        [Test]
        public void Path_TakesANearbyLaneRatherThanSmallRocks()
        {
            SoftWall(x: 20, laneFrom: 8, laneTo: 14);
            NavGridView grid = BuildWithHard(out NativeArray<float> hard);
            var softLegs = new NativeList<byte>(16, Allocator.TempJob);

            NavPlanning.Plan(grid, new float2(5f, 5f), new float2(35f, 5f), 1.5f, 0f, m_Path, softLegs, SoftOptions());

            Assert.That(m_Path[m_Path.Length - 1], Is.EqualTo(new float2(35f, 5f)));
            Assert.That(PassesThroughGap(8f, 15f), Is.True, "A short detour through the lane beats brushing rocks.");
            Assert.That(AnySoft(softLegs), Is.False);
            softLegs.Dispose();
            hard.Dispose();
        }

        [Test]
        public void Path_BrushesThroughSmallRocksWhenTheLaneIsFarAway()
        {
            SoftWall(x: 20, laneFrom: 36, laneTo: 39);
            NavGridView grid = BuildWithHard(out NativeArray<float> hard);
            var softLegs = new NativeList<byte>(16, Allocator.TempJob);

            NavPlanning.Plan(grid, new float2(5f, 5f), new float2(35f, 5f), 1.5f, 0f, m_Path, softLegs, SoftOptions());

            Assert.That(m_Path[m_Path.Length - 1], Is.EqualTo(new float2(35f, 5f)));
            Assert.That(PassesThroughGap(0f, 20f), Is.True, "The lane is a long way round: push through the rocks.");
            Assert.That(AnySoft(softLegs), Is.True, "The leg through the rocks is flagged so the ship slows for it.");
            softLegs.Dispose();
            hard.Dispose();
        }

        [Test]
        public void Path_WithoutBrushingTreatsSmallRocksAsWalls()
        {
            SoftWall(x: 20, laneFrom: 36, laneTo: 39);
            NavGridView grid = BuildWithHard(out NativeArray<float> hard);
            var softLegs = new NativeList<byte>(16, Allocator.TempJob);
            NavPlanOptions options = SoftOptions();
            options.AllowSoft = false;

            NavPlanning.Plan(grid, new float2(5f, 5f), new float2(35f, 5f), 1.5f, 0f, m_Path, softLegs, options);

            Assert.That(PassesThroughGap(35f, 40f), Is.True, "Without brushing the only way is the far lane.");
            Assert.That(AnySoft(softLegs), Is.False);
            softLegs.Dispose();
            hard.Dispose();
        }

        [Test]
        public void Path_ToABuriedGoalEndsNextToIt()
        {
            for (int y = 16; y <= 24; y++)
            for (int x = 16; x <= 24; x++)
                m_Solid[y * k_Size + x] = NavCell.Hard;
            NavGridView grid = BuildWithHard(out NativeArray<float> hard);
            var softLegs = new NativeList<byte>(16, Allocator.TempJob);
            var goal = new float2(20.5f, 20.5f);

            NavPlanning.Plan(grid, new float2(5f, 5f), goal, 1.5f, 0f, m_Path, softLegs, SoftOptions());

            Assert.That(m_Path.Length, Is.GreaterThan(0));
            float2 end = m_Path[m_Path.Length - 1];
            Assert.That(math.distance(end, goal), Is.LessThan(8f), "It gets as close as the ship fits.");
            Assert.That(grid.ClearanceAt(end), Is.GreaterThanOrEqualTo(1.5f), "It stops where the hull fits, not inside the rock.");
            AssertSegmentsClear(grid, new float2(5f, 5f), 1.5f);
            softLegs.Dispose();
            hard.Dispose();
        }

        private static NavPlanOptions SoftOptions()
        {
            NavPlanOptions options = NavPlanOptions.Default;
            options.AllowSoft = true;
            options.MinRequired = 0.7f;
            return options;
        }

        private NavGridView BuildWithHard(out NativeArray<float> hard)
        {
            hard = new NativeArray<float>(k_Size * k_Size, Allocator.TempJob);
            NavPlanning.BuildClearance(m_Solid, k_Size, k_Size, k_Cell, m_Clearance, hard);
            return new NavGridView(float2.zero, k_Cell, k_Size, k_Size, m_Clearance, hard);
        }

        // A full-height band of small rocks at x with an open lane, plus hard walls above and below the lane's ends.
        private void SoftWall(int x, int laneFrom, int laneTo)
        {
            for (int y = 0; y < k_Size; y++)
            {
                if (y >= laneFrom && y <= laneTo)
                    continue;
                m_Solid[y * k_Size + x] = NavCell.Soft;
            }
        }

        private static bool AnySoft(NativeList<byte> softLegs)
        {
            for (int i = 0; i < softLegs.Length; i++)
            {
                if (softLegs[i] != 0)
                    return true;
            }
            return false;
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
