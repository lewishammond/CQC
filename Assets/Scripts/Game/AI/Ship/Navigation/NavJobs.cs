using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.U2D.Physics;

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>
    /// Marks each grid cell solid when a static or kinematic shape overlaps it, or when it lies outside the arena.
    /// Reads the physics world, so it runs between <c>PhysicsStepper2D.ScheduleReads</c> and <c>BeforeSimulate</c>.
    /// Dynamic bodies (ships, loose asteroids, debris) are left to the pilots' live probes.
    /// </summary>
    [BurstCompile]
    internal struct NavOccupancyJob : IJobParallelFor
    {
        public PhysicsWorld World;
        public PhysicsQuery.QueryFilter Filter;
        public float2 Origin;
        public float CellSize;
        public int Width;
        public float2 ArenaCentre;
        public float ArenaRadius;
        [WriteOnly] public NativeArray<byte> Solid;

        public void Execute(int index)
        {
            int2 cell = new(index % Width, index / Width);
            float2 centre = Origin + ((float2)cell + 0.5f) * CellSize;
            if (math.distancesq(centre, ArenaCentre) > ArenaRadius * ArenaRadius)
            {
                Solid[index] = 1;
                return;
            }

            CircleGeometry probe = CircleGeometry.Create(CellSize * 0.5f, centre);
            NativeArray<PhysicsQuery.WorldOverlapResult> hits = World.OverlapGeometry(probe, Filter, Allocator.Temp);
            byte solid = 0;
            for (int i = 0; i < hits.Length; i++)
            {
                PhysicsShape shape = hits[i].shape;
                if (!shape.isValid || shape.isTrigger)
                    continue;
                if (shape.body.type != PhysicsBody.BodyType.Dynamic)
                {
                    solid = 1;
                    break;
                }
            }
            if (hits.IsCreated)
                hits.Dispose();
            Solid[index] = solid;
        }
    }

    /// <summary>
    /// Turns solid cells into clearance: each free cell gets the distance to the nearest solid cell (8-way chamfer
    /// distance transform, two passes), minus half a cell so it measures to the obstacle's edge. Grid only, no physics.
    /// </summary>
    [BurstCompile]
    internal struct NavClearanceJob : IJob
    {
        public float CellSize;
        public int Width;
        public int Height;
        [ReadOnly] public NativeArray<byte> Solid;
        public NativeArray<float> Clearance;

        public void Execute()
        {
            const float far = 1e6f;
            float straight = CellSize;
            float diagonal = CellSize * math.SQRT2;
            for (int i = 0; i < Clearance.Length; i++)
                Clearance[i] = Solid[i] != 0 ? 0f : far;

            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                float d = Clearance[i];
                if (d == 0f)
                    continue;
                if (x > 0) d = math.min(d, Clearance[i - 1] + straight);
                if (y > 0)
                {
                    d = math.min(d, Clearance[i - Width] + straight);
                    if (x > 0) d = math.min(d, Clearance[i - Width - 1] + diagonal);
                    if (x < Width - 1) d = math.min(d, Clearance[i - Width + 1] + diagonal);
                }
                Clearance[i] = d;
            }

            for (int y = Height - 1; y >= 0; y--)
            for (int x = Width - 1; x >= 0; x--)
            {
                int i = y * Width + x;
                float d = Clearance[i];
                if (d == 0f)
                    continue;
                if (x < Width - 1) d = math.min(d, Clearance[i + 1] + straight);
                if (y < Height - 1)
                {
                    d = math.min(d, Clearance[i + Width] + straight);
                    if (x < Width - 1) d = math.min(d, Clearance[i + Width + 1] + diagonal);
                    if (x > 0) d = math.min(d, Clearance[i + Width - 1] + diagonal);
                }
                Clearance[i] = d;
            }

            float half = CellSize * 0.5f;
            for (int i = 0; i < Clearance.Length; i++)
            {
                if (Clearance[i] > 0f)
                    Clearance[i] = math.max(half * 0.5f, Clearance[i] - half);
            }
        }
    }

    /// <summary>
    /// Plans a path on the clearance grid: A* where cells narrower than the ship's required clearance are walls, and
    /// tight-but-passable lanes cost a little extra so ships prefer open space without fearing gaps. Then pulls the
    /// path tight (drops every waypoint the ship can fly past in a straight line). Grid only, no physics.
    /// </summary>
    [BurstCompile]
    internal struct NavPathJob : IJob
    {
        public NavGridView Grid;
        public float2 Start;
        public float2 Goal;
        public float Required;
        public float TightCost;
        public float GraceDistance;
        public int MaxExpansions;
        public NativeList<float2> Waypoints;

        public void Execute()
        {
            Waypoints.Clear();
            if (!Grid.IsCreated)
                return;

            int count = Grid.Width * Grid.Height;
            int2 startCell = math.clamp(Grid.CellOf(Start), 0, new int2(Grid.Width - 1, Grid.Height - 1));
            int2 goalCell = math.clamp(Grid.CellOf(Goal), 0, new int2(Grid.Width - 1, Grid.Height - 1));
            int startIndex = Grid.IndexOf(startCell);
            int goalIndex = Grid.IndexOf(goalCell);

            var cost = new NativeArray<float>(count, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var parent = new NativeArray<int>(count, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            var state = new NativeArray<byte>(count, Allocator.Temp); // 0 unseen, 1 open, 2 closed
            var open = new NativeList<HeapNode>(256, Allocator.Temp);

            cost[startIndex] = 0f;
            parent[startIndex] = -1;
            state[startIndex] = 1;
            Push(ref open, Heuristic(startCell, goalCell), startIndex);

            int best = startIndex;
            float bestH = Heuristic(startCell, goalCell);
            int expansions = 0;
            bool reached = false;

            while (open.Length > 0 && expansions++ < MaxExpansions)
            {
                int current = Pop(ref open);
                if (state[current] == 2)
                    continue;
                state[current] = 2;
                if (current == goalIndex)
                {
                    reached = true;
                    best = current;
                    break;
                }

                int2 cell = Grid.CellAt(current);
                float h = Heuristic(cell, goalCell);
                if (h < bestH)
                {
                    bestH = h;
                    best = current;
                }

                for (int n = 0; n < 8; n++)
                {
                    int2 next = cell + Offset(n);
                    if (!Grid.InBounds(next))
                        continue;
                    int nextIndex = Grid.IndexOf(next);
                    if (state[nextIndex] == 2 || !Passable(next, nextIndex, goalIndex))
                        continue;
                    // No corner cutting between two blocked cells.
                    if (n >= 4 && (!Passable(new int2(next.x, cell.y), -1, goalIndex) || !Passable(new int2(cell.x, next.y), -1, goalIndex)))
                        continue;

                    float step = (n >= 4 ? math.SQRT2 : 1f) * Grid.CellSize;
                    float spare = math.max(0f, Grid.Clearance[nextIndex] - Required);
                    float g = cost[current] + step * (1f + TightCost / (spare + 0.5f));
                    if (state[nextIndex] == 1 && g >= cost[nextIndex])
                        continue;

                    cost[nextIndex] = g;
                    parent[nextIndex] = current;
                    state[nextIndex] = 1;
                    Push(ref open, g + Heuristic(next, goalCell), nextIndex);
                }
            }

            // Walk back from the goal (or the closest cell we got to) into a cell list, start first.
            var cells = new NativeList<float2>(64, Allocator.Temp);
            for (int at = best; at >= 0; at = parent[at])
            {
                cells.Add(Grid.CentreOf(Grid.CellAt(at)));
                if (at == startIndex)
                    break;
            }
            Reverse(ref cells);
            if (cells.Length > 0)
                cells[0] = Start;
            if (reached)
                cells.Add(Goal);

            // String pulling: from each anchor, jump to the farthest point still in a straight clear line.
            int anchor = 0;
            while (anchor < cells.Length - 1)
            {
                int far = anchor + 1;
                for (int j = cells.Length - 1; j > anchor + 1; j--)
                {
                    float grace = anchor == 0 ? GraceDistance : 0f;
                    if (Grid.SegmentClear(cells[anchor], cells[j], Required, grace))
                    {
                        far = j;
                        break;
                    }
                }
                Waypoints.Add(cells[far]);
                anchor = far;
            }

            cost.Dispose();
            parent.Dispose();
            state.Dispose();
            open.Dispose();
            cells.Dispose();
        }

        private bool Passable(int2 cell, int index, int goalIndex)
        {
            if (!Grid.InBounds(cell))
                return false;
            if (index < 0)
                index = Grid.IndexOf(cell);
            if (index == goalIndex)
                return true;
            float2 centre = Grid.CentreOf(cell);
            // Near the start the ship may already be closer to a wall than it likes; let it leave.
            if (math.distance(centre, Start) <= GraceDistance)
                return Grid.Clearance[index] > 0f;
            return Grid.Clearance[index] >= Required;
        }

        private float Heuristic(int2 a, int2 b)
        {
            int2 d = math.abs(a - b);
            int lo = math.min(d.x, d.y);
            int hi = math.max(d.x, d.y);
            return (lo * math.SQRT2 + (hi - lo)) * Grid.CellSize;
        }

        private static int2 Offset(int n) => n switch
        {
            0 => new int2(1, 0),
            1 => new int2(-1, 0),
            2 => new int2(0, 1),
            3 => new int2(0, -1),
            4 => new int2(1, 1),
            5 => new int2(-1, 1),
            6 => new int2(1, -1),
            _ => new int2(-1, -1),
        };

        private struct HeapNode
        {
            public float F;
            public int Index;
        }

        // Binary min-heap on f score.
        private static void Push(ref NativeList<HeapNode> heap, float f, int index)
        {
            heap.Add(new HeapNode { F = f, Index = index });
            int i = heap.Length - 1;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (heap[up].F <= heap[i].F)
                    break;
                (heap[up], heap[i]) = (heap[i], heap[up]);
                i = up;
            }
        }

        private static int Pop(ref NativeList<HeapNode> heap)
        {
            int result = heap[0].Index;
            int last = heap.Length - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int left = i * 2 + 1;
                if (left >= heap.Length)
                    break;
                int right = left + 1;
                int smallest = right < heap.Length && heap[right].F < heap[left].F ? right : left;
                if (heap[i].F <= heap[smallest].F)
                    break;
                (heap[smallest], heap[i]) = (heap[i], heap[smallest]);
                i = smallest;
            }
            return result;
        }

        private static void Reverse(ref NativeList<float2> list)
        {
            for (int a = 0, b = list.Length - 1; a < b; a++, b--)
                (list[a], list[b]) = (list[b], list[a]);
        }
    }

    /// <summary>One circle cast a pilot asked for: how far its hull can travel along a direction before hitting anything.</summary>
    internal struct NavProbe
    {
        public float2 Origin;
        public float2 Translation;
        public float Radius;
        public PhysicsBody IgnoreA;
        public PhysicsBody IgnoreB;
    }

    /// <summary>
    /// Circle-casts every pilot's probes against the live world (ships, loose asteroids, debris, walls): the fraction
    /// of each probe that is free. Reads the physics world, so it runs between ScheduleReads and BeforeSimulate.
    /// </summary>
    [BurstCompile]
    internal struct NavProbeJob : IJobParallelFor
    {
        public PhysicsWorld World;
        public PhysicsQuery.QueryFilter Filter;
        [ReadOnly] public NativeArray<NavProbe> Probes;
        [WriteOnly] public NativeArray<float> Free;

        public void Execute(int index)
        {
            NavProbe probe = Probes[index];
            CircleGeometry hull = CircleGeometry.Create(probe.Radius, probe.Origin);
            NativeArray<PhysicsQuery.WorldCastResult> hits =
                World.CastGeometry(hull, probe.Translation, Filter, PhysicsQuery.WorldCastMode.AllSorted, Allocator.Temp);
            float free = 1f;
            for (int i = 0; i < hits.Length; i++)
            {
                PhysicsShape shape = hits[i].shape;
                if (!shape.isValid || shape.isTrigger)
                    continue;
                PhysicsBody body = shape.body;
                if (body == probe.IgnoreA || body == probe.IgnoreB)
                    continue;
                free = hits[i].fraction;
                break;
            }
            if (hits.IsCreated)
                hits.Dispose();
            Free[index] = free;
        }
    }
}

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>
    /// Runs the navigation jobs synchronously on the calling thread, for tests and editor tools. Gameplay goes through
    /// <see cref="NavWorld"/>, which schedules them on workers.
    /// </summary>
    public static class NavPlanning
    {
        /// <summary>Fills <paramref name="clearance"/> from <paramref name="solid"/> (1 = blocked cell).</summary>
        public static void BuildClearance(NativeArray<byte> solid, int width, int height, float cellSize, NativeArray<float> clearance)
            => new NavClearanceJob { Solid = solid, Clearance = clearance, Width = width, Height = height, CellSize = cellSize }.Run();

        /// <summary>Plans a path on <paramref name="grid"/> into <paramref name="waypoints"/> (start excluded, goal last).</summary>
        public static void Plan(NavGridView grid, float2 start, float2 goal, float required, float graceDistance,
            NativeList<float2> waypoints, float tightCost = 0.75f)
            => new NavPathJob
            {
                Grid = grid, Start = start, Goal = goal, Required = required, TightCost = tightCost,
                GraceDistance = graceDistance, MaxExpansions = 100000, Waypoints = waypoints,
            }.Run();
    }
}
