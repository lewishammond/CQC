using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.U2D.Physics;

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>Cell values written by <see cref="NavOccupancyJob"/>.</summary>
    public static class NavCell
    {
        public const byte Free = 0;
        /// <summary>A wall: big rock, station, arena edge.</summary>
        public const byte Hard = 1;
        /// <summary>Only small obstacles (see <see cref="NavObstacles.IsSmall"/>): passable for a small hit.</summary>
        public const byte Soft = 2;
    }

    /// <summary>
    /// Marks each grid cell hard when a big static or kinematic shape overlaps it (or it lies outside the arena), soft
    /// when only small ones do. Reads the physics world, so it runs between <c>PhysicsStepper2D.ScheduleReads</c> and
    /// <c>BeforeSimulate</c>. Dynamic bodies count too while they drift slower than <see cref="MaxDynamicSpeed"/>
    /// (asteroids, cargo and debris that physics can push); ships (<see cref="Ships"/>) and anything faster are left
    /// to the pilots' live probes. The grid is rebuilt every second, so drifting rocks stay roughly in place on it.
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
        public float SoftRadius;
        /// <summary>Dynamic bodies moving faster than this (m/s) are ignored; 0 = ignore every dynamic body.</summary>
        public float MaxDynamicSpeed;
        /// <summary>Ship bodies: never obstacles on the grid (they move; pilots dodge them live).</summary>
        [ReadOnly] public NativeArray<PhysicsBody> Ships;
        [WriteOnly] public NativeArray<byte> Solid;

        private bool IsShip(PhysicsBody body)
        {
            for (int i = 0; i < Ships.Length; i++)
            {
                if (Ships[i].Equals(body))
                    return true;
            }
            return false;
        }

        public void Execute(int index)
        {
            int2 cell = new(index % Width, index / Width);
            float2 centre = Origin + ((float2)cell + 0.5f) * CellSize;
            if (math.distancesq(centre, ArenaCentre) > ArenaRadius * ArenaRadius)
            {
                Solid[index] = NavCell.Hard;
                return;
            }

            CircleGeometry probe = CircleGeometry.Create(CellSize * 0.5f, centre);
            NativeArray<PhysicsQuery.WorldOverlapResult> hits = World.OverlapGeometry(probe, Filter, Allocator.Temp);
            byte solid = NavCell.Free;
            for (int i = 0; i < hits.Length; i++)
            {
                PhysicsShape shape = hits[i].shape;
                if (!shape.isValid || shape.isTrigger)
                    continue;
                PhysicsBody body = shape.body;
                if (body.type == PhysicsBody.BodyType.Dynamic)
                {
                    float2 velocity = body.linearVelocity;
                    if (MaxDynamicSpeed <= 0f || math.lengthsq(velocity) > MaxDynamicSpeed * MaxDynamicSpeed || IsShip(body))
                        continue;
                    // A drifting prop: same small/big rule as fixed ones.
                    float2 extents = body.GetAABB().extents;
                    if (SoftRadius > 0f && math.max(extents.x, extents.y) <= SoftRadius)
                    {
                        solid = NavCell.Soft;
                        continue;
                    }
                    solid = NavCell.Hard;
                    break;
                }
                if (NavObstacles.IsSmall(body, SoftRadius))
                {
                    solid = NavCell.Soft;
                    continue;
                }
                solid = NavCell.Hard;
                break;
            }
            if (hits.IsCreated)
                hits.Dispose();
            Solid[index] = solid;
        }
    }

    /// <summary>
    /// Turns solid cells into clearance: each free cell gets the distance to the nearest solid cell (8-way chamfer
    /// distance transform, two passes), minus half a cell so it measures to the obstacle's edge. <see cref="Clearance"/>
    /// counts every obstacle; <see cref="HardClearance"/> (optional) only hard ones, so planners can see what is left
    /// once small rocks are allowed. Grid only, no physics.
    /// </summary>
    [BurstCompile]
    internal struct NavClearanceJob : IJob
    {
        public float CellSize;
        public int Width;
        public int Height;
        [ReadOnly] public NativeArray<byte> Solid;
        public NativeArray<float> Clearance;
        public NativeArray<float> HardClearance;

        public void Execute()
        {
            Build(Clearance, hardOnly: false);
            if (HardClearance.IsCreated && HardClearance.Length == Clearance.Length)
                Build(HardClearance, hardOnly: true);
        }

        private void Build(NativeArray<float> clearance, bool hardOnly)
        {
            const float far = 1e6f;
            float straight = CellSize;
            float diagonal = CellSize * math.SQRT2;
            for (int i = 0; i < clearance.Length; i++)
            {
                bool solid = hardOnly ? Solid[i] == NavCell.Hard : Solid[i] != NavCell.Free;
                clearance[i] = solid ? 0f : far;
            }

            for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int i = y * Width + x;
                float d = clearance[i];
                if (d == 0f)
                    continue;
                if (x > 0) d = math.min(d, clearance[i - 1] + straight);
                if (y > 0)
                {
                    d = math.min(d, clearance[i - Width] + straight);
                    if (x > 0) d = math.min(d, clearance[i - Width - 1] + diagonal);
                    if (x < Width - 1) d = math.min(d, clearance[i - Width + 1] + diagonal);
                }
                clearance[i] = d;
            }

            for (int y = Height - 1; y >= 0; y--)
            for (int x = Width - 1; x >= 0; x--)
            {
                int i = y * Width + x;
                float d = clearance[i];
                if (d == 0f)
                    continue;
                if (x < Width - 1) d = math.min(d, clearance[i + 1] + straight);
                if (y < Height - 1)
                {
                    d = math.min(d, clearance[i + Width] + straight);
                    if (x < Width - 1) d = math.min(d, clearance[i + Width + 1] + diagonal);
                    if (x > 0) d = math.min(d, clearance[i + Width - 1] + diagonal);
                }
                clearance[i] = d;
            }

            float half = CellSize * 0.5f;
            for (int i = 0; i < clearance.Length; i++)
            {
                if (clearance[i] > 0f)
                    clearance[i] = math.max(half * 0.5f, clearance[i] - half);
            }
        }
    }

    /// <summary>
    /// Plans a path on the clearance grid: A* where cells narrower than the ship's required clearance are walls, and
    /// tight-but-passable lanes cost a little extra so ships prefer open space without fearing gaps. With
    /// <see cref="AllowSoft"/> the ship may also cross small rocks at <see cref="SoftCost"/> extra per metre, so it takes
    /// an open lane when one is near and pushes through when the detour is long.
    /// <list type="bullet">
    /// <item>A goal buried in an obstacle (a target hugging a rock) is moved to the nearest cell the ship fits in.</item>
    /// <item>If the goal can't be reached, it tries again with <see cref="MinRequired"/> (bare hull, no margin) before
    /// settling for the closest point it got to.</item>
    /// </list>
    /// Then pulls the path tight (drops every waypoint the ship can fly past in a straight line) without cutting new
    /// corners through small rocks, and flags each leg that crosses them in <see cref="SoftLegs"/>. Grid only, no physics.
    /// </summary>
    [BurstCompile]
    internal struct NavPathJob : IJob
    {
        public NavGridView Grid;
        public float2 Start;
        public float2 Goal;
        public float Required;
        public float MinRequired;
        public float TightCost;
        public bool AllowSoft;
        public float SoftCost;
        public float GraceDistance;
        public float SnapRadius;
        public int MaxExpansions;
        public NativeList<float2> Waypoints;
        public NativeList<byte> SoftLegs;

        private struct Search
        {
            public NativeArray<float> Cost;
            public NativeArray<int> Parent;
            public NativeArray<byte> State; // 0 unseen, 1 open, 2 closed
            public NativeList<HeapNode> Open;
        }

        public void Execute()
        {
            Waypoints.Clear();
            SoftLegs.Clear();
            if (!Grid.IsCreated)
                return;

            int count = Grid.Width * Grid.Height;
            var search = new Search
            {
                Cost = new NativeArray<float>(count, Allocator.Temp, NativeArrayOptions.UninitializedMemory),
                Parent = new NativeArray<int>(count, Allocator.Temp, NativeArrayOptions.UninitializedMemory),
                State = new NativeArray<byte>(count, Allocator.Temp),
                Open = new NativeList<HeapNode>(256, Allocator.Temp),
            };

            float required = Required;
            bool reached = Run(ref search, required, out int best, out int startIndex, out int goalIndex, out bool snapped);
            if (!reached && MinRequired > 0f && MinRequired < Required - 1e-3f)
            {
                required = MinRequired;
                reached = Run(ref search, required, out best, out startIndex, out goalIndex, out snapped);
            }

            // Walk back from the goal (or the closest cell we got to) into a cell list, start first.
            var cells = new NativeList<float2>(64, Allocator.Temp);
            var soft = new NativeList<bool>(64, Allocator.Temp);
            for (int at = best; at >= 0; at = search.Parent[at])
            {
                cells.Add(Grid.CentreOf(Grid.CellAt(at)));
                soft.Add(AllowSoft && Grid.Clearance[at] < required);
                if (at == startIndex)
                    break;
            }
            Reverse(ref cells);
            Reverse(ref soft);
            if (cells.Length > 0)
            {
                cells[0] = Start;
                soft[0] = false;
            }
            // A snapped goal ends on the snapped cell (already last): as close as the ship fits.
            if (reached && !snapped)
            {
                cells.Add(Goal);
                soft.Add(false);
            }

            PullTight(cells, soft, required);

            search.Cost.Dispose();
            search.Parent.Dispose();
            search.State.Dispose();
            search.Open.Dispose();
            cells.Dispose();
            soft.Dispose();
        }

        private bool Run(ref Search search, float required, out int best, out int startIndex, out int goalIndex, out bool snapped)
        {
            int2 max = new(Grid.Width - 1, Grid.Height - 1);
            int2 startCell = math.clamp(Grid.CellOf(Start), 0, max);
            int2 goalCell = math.clamp(Grid.CellOf(Goal), 0, max);
            startIndex = Grid.IndexOf(startCell);
            goalIndex = Grid.IndexOf(goalCell);
            snapped = false;

            // A goal with no way in at all is moved to the nearest cell the ship fits in.
            if (!Enterable(goalCell, required) && TrySnap(goalCell, required, out int2 snappedCell))
            {
                goalCell = snappedCell;
                goalIndex = Grid.IndexOf(goalCell);
                snapped = true;
            }

            for (int i = 0; i < search.State.Length; i++)
                search.State[i] = 0;
            search.Open.Clear();
            search.Cost[startIndex] = 0f;
            search.Parent[startIndex] = -1;
            search.State[startIndex] = 1;
            Push(ref search.Open, Heuristic(startCell, goalCell), startIndex);

            best = startIndex;
            float bestH = Heuristic(startCell, goalCell);
            int expansions = 0;

            while (search.Open.Length > 0)
            {
                int current = Pop(ref search.Open);
                if (search.State[current] == 2)
                    continue;
                // Only real expansions count; stale heap entries would otherwise use up the budget.
                if (++expansions > MaxExpansions)
                    break;
                search.State[current] = 2;
                if (current == goalIndex)
                {
                    best = current;
                    return true;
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
                    if (search.State[nextIndex] == 2 || !Passable(next, nextIndex, goalIndex, required))
                        continue;
                    // No corner cutting between two blocked cells.
                    if (n >= 4 && (!Passable(new int2(next.x, cell.y), -1, goalIndex, required)
                                   || !Passable(new int2(cell.x, next.y), -1, goalIndex, required)))
                        continue;

                    float step = (n >= 4 ? math.SQRT2 : 1f) * Grid.CellSize;
                    float clearance = Grid.Clearance[nextIndex];
                    float spare = math.max(0f, clearance - required);
                    float g = search.Cost[current] + step * (1f + TightCost / (spare + 0.5f));
                    if (AllowSoft && clearance < required && nextIndex != goalIndex)
                        g += step * SoftCost;
                    if (search.State[nextIndex] == 1 && g >= search.Cost[nextIndex])
                        continue;

                    search.Cost[nextIndex] = g;
                    search.Parent[nextIndex] = current;
                    search.State[nextIndex] = 1;
                    Push(ref search.Open, g + Heuristic(next, goalCell), nextIndex);
                }
            }
            return false;
        }

        // String pulling: from each anchor, jump to the farthest point still in a straight clear line. A shortcut may
        // cross small rocks only where the planned path already did, so a path that took a lane keeps to it.
        private void PullTight(NativeList<float2> cells, NativeList<bool> soft, float required)
        {
            int anchor = 0;
            while (anchor < cells.Length - 1)
            {
                int far = anchor + 1;
                bool legSoft = false;
                bool found = false;
                for (int j = cells.Length - 1; j > anchor + 1 && !found; j--)
                {
                    float grace = anchor == 0 ? GraceDistance : 0f;
                    if (Grid.SegmentClear(cells[anchor], cells[j], required, grace))
                    {
                        far = j;
                        found = true;
                    }
                    else if (AllowSoft && AllSoft(soft, anchor + 1, j - 1) && Grid.SegmentClear(cells[anchor], cells[j], required, grace, hard: true))
                    {
                        far = j;
                        legSoft = true;
                        found = true;
                    }
                }
                if (!found)
                    legSoft = AllowSoft && (soft[far] || soft[anchor]);
                Waypoints.Add(cells[far]);
                SoftLegs.Add(legSoft ? (byte)1 : (byte)0);
                anchor = far;
            }
        }

        private static bool AllSoft(NativeList<bool> soft, int from, int to)
        {
            for (int i = from; i <= to; i++)
            {
                if (!soft[i])
                    return false;
            }
            return true;
        }

        private float ClearanceFor(int index) => AllowSoft ? Grid.HardClearance[index] : Grid.Clearance[index];

        private bool Passable(int2 cell, int index, int goalIndex, float required)
        {
            if (!Grid.InBounds(cell))
                return false;
            if (index < 0)
                index = Grid.IndexOf(cell);
            if (index == goalIndex)
                return true;
            float clearance = ClearanceFor(index);
            // Near the start the ship may already be closer to a wall than it likes; let it leave.
            if (math.distance(Grid.CentreOf(cell), Start) <= GraceDistance)
                return clearance > 0f;
            return clearance >= required;
        }

        // The goal cell can be stepped into when it fits the ship itself or touches a cell that does.
        private bool Enterable(int2 goalCell, float required)
        {
            if (ClearanceFor(Grid.IndexOf(goalCell)) >= required)
                return true;
            for (int n = 0; n < 8; n++)
            {
                int2 next = goalCell + Offset(n);
                if (Grid.InBounds(next) && ClearanceFor(Grid.IndexOf(next)) >= required)
                    return true;
            }
            return false;
        }

        private bool TrySnap(int2 goalCell, float required, out int2 snapped)
        {
            snapped = goalCell;
            int reach = (int)math.ceil(SnapRadius / Grid.CellSize);
            float bestSq = float.MaxValue;
            for (int dy = -reach; dy <= reach; dy++)
            for (int dx = -reach; dx <= reach; dx++)
            {
                int2 cell = goalCell + new int2(dx, dy);
                if (!Grid.InBounds(cell))
                    continue;
                float distanceSq = dx * dx + dy * dy;
                if (distanceSq >= bestSq || distanceSq > reach * reach)
                    continue;
                if (ClearanceFor(Grid.IndexOf(cell)) >= required)
                {
                    bestSq = distanceSq;
                    snapped = cell;
                }
            }
            return bestSq < float.MaxValue;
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

        private static void Reverse<T>(ref NativeList<T> list) where T : unmanaged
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
        public float SoftRadius;
        public PhysicsBody IgnoreA;
        public PhysicsBody IgnoreB;
    }

    /// <summary>
    /// Circle-casts every pilot's probes against the live world (ships, rocks, debris, walls): the free fraction of
    /// each probe up to the first obstacle of any kind (<see cref="Free"/>) and up to the first one that isn't small
    /// (<see cref="HardFree"/>). Reads the physics world, so it runs between ScheduleReads and BeforeSimulate.
    /// </summary>
    [BurstCompile]
    internal struct NavProbeJob : IJobParallelFor
    {
        public PhysicsWorld World;
        public PhysicsQuery.QueryFilter Filter;
        [ReadOnly] public NativeArray<NavProbe> Probes;
        [WriteOnly] public NativeArray<float> Free;
        [WriteOnly] public NativeArray<float> HardFree;

        public void Execute(int index)
        {
            NavProbe probe = Probes[index];
            CircleGeometry hull = CircleGeometry.Create(probe.Radius, probe.Origin);
            NativeArray<PhysicsQuery.WorldCastResult> hits =
                World.CastGeometry(hull, probe.Translation, Filter, PhysicsQuery.WorldCastMode.AllSorted, Allocator.Temp);
            float free = 1f;
            float hardFree = 1f;
            for (int i = 0; i < hits.Length; i++)
            {
                PhysicsShape shape = hits[i].shape;
                if (!shape.isValid || shape.isTrigger)
                    continue;
                PhysicsBody body = shape.body;
                if (body == probe.IgnoreA || body == probe.IgnoreB)
                    continue;
                free = math.min(free, hits[i].fraction);
                if (NavObstacles.IsSmall(body, probe.SoftRadius))
                    continue;
                hardFree = hits[i].fraction;
                break;
            }
            if (hits.IsCreated)
                hits.Dispose();
            Free[index] = free;
            HardFree[index] = hardFree;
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
        /// <summary>
        /// Fills <paramref name="clearance"/> from <paramref name="solid"/> (<see cref="NavCell"/> values), and
        /// <paramref name="hardClearance"/> too when given (pass <c>default</c> to skip it).
        /// </summary>
        public static void BuildClearance(NativeArray<byte> solid, int width, int height, float cellSize, NativeArray<float> clearance,
            NativeArray<float> hardClearance = default)
        {
            // Jobs refuse unassigned containers, so skip the hard pass with an empty array.
            bool skipHard = !hardClearance.IsCreated;
            if (skipHard)
                hardClearance = new NativeArray<float>(0, Allocator.TempJob);
            new NavClearanceJob
            {
                Solid = solid, Clearance = clearance, HardClearance = hardClearance, Width = width, Height = height, CellSize = cellSize,
            }.Run();
            if (skipHard)
                hardClearance.Dispose();
        }

        /// <summary>Plans a path on <paramref name="grid"/> into <paramref name="waypoints"/> (start excluded, goal last).</summary>
        public static void Plan(NavGridView grid, float2 start, float2 goal, float required, float graceDistance,
            NativeList<float2> waypoints, float tightCost = 0.75f)
        {
            var softLegs = new NativeList<byte>(16, Allocator.TempJob);
            Plan(grid, start, goal, required, graceDistance, waypoints, softLegs, new NavPlanOptions { TightCost = tightCost });
            softLegs.Dispose();
        }

        /// <summary>
        /// Plans a path with the full options; <paramref name="softLegs"/> gets one entry per waypoint, 1 when the leg
        /// to it crosses small rocks.
        /// </summary>
        public static void Plan(NavGridView grid, float2 start, float2 goal, float required, float graceDistance,
            NativeList<float2> waypoints, NativeList<byte> softLegs, NavPlanOptions options)
            => new NavPathJob
            {
                Grid = grid, Start = start, Goal = goal, Required = required, MinRequired = options.MinRequired,
                TightCost = options.TightCost, AllowSoft = options.AllowSoft, SoftCost = options.SoftCost,
                GraceDistance = graceDistance, SnapRadius = options.SnapRadius, MaxExpansions = grid.Width * grid.Height,
                Waypoints = waypoints, SoftLegs = softLegs,
            }.Run();
    }

    /// <summary>Path planning options beyond the start, goal and clearance.</summary>
    public struct NavPlanOptions
    {
        /// <summary>Extra cost for tight-but-passable cells, so ships favour wide lanes.</summary>
        public float TightCost;
        /// <summary>May the path cross small rocks?</summary>
        public bool AllowSoft;
        /// <summary>Extra cost per metre of small rocks crossed.</summary>
        public float SoftCost;
        /// <summary>Fallback clearance when the goal can't be reached with the required one (0 = no fallback).</summary>
        public float MinRequired;
        /// <summary>How far a goal buried in an obstacle may be moved to a cell the ship fits in, in metres.</summary>
        public float SnapRadius;

        public static NavPlanOptions Default => new() { TightCost = 0.75f, SoftCost = 4f, SnapRadius = 12f };
    }
}
