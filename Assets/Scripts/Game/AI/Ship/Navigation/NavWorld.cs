using System.Collections.Generic;
using CQC.Game.Arena;
using CQC.Game.Physics;
using CQC.Game.Ship;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>
    /// The AI's map of the level and its job scheduler. Everything heavy runs on workers:
    /// <list type="bullet">
    /// <item>Clearance grid: static/kinematic shapes, and slow-drifting dynamic props (not ships), are sampled into a grid (a physics-reading job between
    /// <see cref="PhysicsStepper2D.ScheduleReads"/> and <see cref="PhysicsStepper2D.BeforeSimulate"/>), then a distance
    /// transform job turns it into clearance, completed the next frame. Rebuilt when the arena appears or an obstacle
    /// changes (<see cref="ObstacleChanges"/>), at most once a second.</item>
    /// <item>Paths: requests queue up during the fixed step, are scheduled in LateUpdate and land the next frame.</item>
    /// <item>Probes: every pilot's hull circle casts are batched into one job per fixed step; results land for the next
    /// step.</item>
    /// </list>
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class NavWorld
    {
        private const int k_MaxPathsPerFrame = 8;
        private const int k_MaxCells = 200 * 200;
        private const float k_MinCellSize = 0.8f;
        private const float k_RebuildInterval = 1f;
        private const float k_ArenaSearchInterval = 1f;
        // Dynamic props (asteroids, cargo, debris) drifting slower than this go on the grid as obstacles.
        private const float k_MaxDynamicObstacleSpeed = 2f;

        private sealed class GridBuffers
        {
            public float2 Origin;
            public float CellSize;
            public int Width;
            public int Height;
            public NativeArray<byte> Solid;
            public NativeArray<float> Clearance;
            public NativeArray<float> HardClearance;
            public JobHandle Readers;

            public NavGridView View => new(Origin, CellSize, Width, Height, Clearance, HardClearance);

            public void Dispose()
            {
                Readers.Complete();
                if (Solid.IsCreated) Solid.Dispose();
                if (Clearance.IsCreated) Clearance.Dispose();
                if (HardClearance.IsCreated) HardClearance.Dispose();
            }
        }

        private sealed class RunningPath
        {
            public NavPathRequest Request;
            public NativeList<float2> Result;
            public NativeList<byte> SoftLegs;
            public JobHandle Handle;
            public int Frame;
        }

        // Disposed and nulled by DisposeAll (after their jobs complete), not by the auto cleanup.
        [NoAutoStaticsCleanup] private static GridBuffers s_Current;
        [NoAutoStaticsCleanup] private static GridBuffers s_Building;
        [NoAutoStaticsCleanup] private static JobHandle s_OccupancyHandle;
        private static bool s_OccupancyRunning;
        [NoAutoStaticsCleanup] private static JobHandle s_ClearanceHandle;
        private static bool s_ClearanceRunning;
        private static int s_ClearanceFrame;

        private static ArenaBounds s_Arena;
        private static float s_ArenaRadius;
        private static float s_NextArenaSearch;
        private static bool s_RebuildWanted;
        private static float s_NextRebuild;
        private static int s_SettleRebuilds;

        private static readonly List<NavPathRequest> s_QueuedPaths = new();
        private static readonly List<RunningPath> s_RunningPaths = new();
        private static readonly Stack<RunningPath> s_PathPool = new();

        private static readonly List<NavProbeSet> s_Submitted = new();
        private static readonly List<NavProbeSet> s_Casting = new();
        [NoAutoStaticsCleanup] private static NativeArray<NavProbe> s_Probes;
        [NoAutoStaticsCleanup] private static NativeArray<float> s_Free;
        [NoAutoStaticsCleanup] private static NativeArray<float> s_HardFree;
        // Ship bodies the occupancy job must not mark as obstacles; refilled at each grid build.
        [NoAutoStaticsCleanup] private static NativeArray<PhysicsBody> s_ShipBodies;
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_CompleteReadsMarker = new("NavWorld.CompleteReads");
        private static float s_SoftRadius;
        [NoAutoStaticsCleanup] private static JobHandle s_ProbeHandle;
        private static bool s_ProbesRunning;
        private static int s_Step;

        /// <summary>True once a clearance grid exists for the current arena.</summary>
        public static bool HasGrid => s_Current != null;

        /// <summary>The current clearance grid (check <see cref="HasGrid"/>). Safe to read on the main thread.</summary>
        public static NavGridView Grid => s_Current != null ? s_Current.View : default;

        /// <summary>Game time the current grid was finished (for debug).</summary>
        public static float GridTime { get; private set; }

        /// <summary>
        /// Obstacles that fit within this radius (metres) are mapped as small rocks a ship may brush past. Set by the
        /// pilots from their navigation settings; changing it rebuilds the grid.
        /// </summary>
        public static float SoftRadius
        {
            get => s_SoftRadius;
            set
            {
                if (Mathf.Approximately(value, s_SoftRadius))
                    return;
                s_SoftRadius = value;
                if (s_Current != null)
                    s_RebuildWanted = true;
            }
        }

        /// <summary>Queues a path plan; replaces any earlier pending ask for the same request.</summary>
        public static void RequestPath(NavPathRequest request, Vector2 from, Vector2 to, float requiredClearance, float graceDistance)
            => RequestPath(request, from, to, requiredClearance, graceDistance, NavPlanOptions.Default);

        /// <summary>Queues a path plan with full options; replaces any earlier pending ask for the same request.</summary>
        public static void RequestPath(NavPathRequest request, Vector2 from, Vector2 to, float requiredClearance, float graceDistance,
            NavPlanOptions options)
        {
            if (request == null)
                return;
            request.Start = from;
            request.RequestedGoal = to;
            request.Required = requiredClearance;
            request.Grace = graceDistance;
            request.Options = options;
            if (!request.IsPending)
            {
                request.IsPending = true;
                s_QueuedPaths.Add(request);
            }
        }

        /// <summary>Asks for <paramref name="set"/>'s probes to be cast in the next fixed step. Call once per step.</summary>
        public static void SubmitProbes(NavProbeSet set)
        {
            if (set == null || set.SubmittedStep == s_Step)
                return;
            set.SubmittedStep = s_Step;
            s_Submitted.Add(set);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            PhysicsStepper2D.ScheduleReads += OnScheduleReads;
            PhysicsStepper2D.BeforeSimulate += OnBeforeSimulate;
            ObstacleChanges.Changed += OnObstacleChanged;
            var driver = new GameObject(nameof(NavWorld)) { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(driver);
            driver.AddComponent<NavWorldDriver>();
        }

        [OnExitingPlayMode]
        private static void DisposeAll()
        {
            CompletePaths(force: true);
            s_OccupancyHandle.Complete();
            s_ClearanceHandle.Complete();
            s_ProbeHandle.Complete();
            s_Current?.Dispose();
            s_Building?.Dispose();
            s_Current = null;
            s_Building = null;
            while (s_PathPool.Count > 0)
            {
                RunningPath pooled = s_PathPool.Pop();
                if (pooled.Result.IsCreated)
                    pooled.Result.Dispose();
                if (pooled.SoftLegs.IsCreated)
                    pooled.SoftLegs.Dispose();
            }
            if (s_Probes.IsCreated) s_Probes.Dispose();
            if (s_Free.IsCreated) s_Free.Dispose();
            if (s_HardFree.IsCreated) s_HardFree.Dispose();
            if (s_ShipBodies.IsCreated) s_ShipBodies.Dispose();
            s_ShipBodies = default;
            s_Probes = default;
            s_Free = default;
            s_HardFree = default;
            s_ProbesRunning = false;
            s_OccupancyRunning = false;
            s_ClearanceRunning = false;
        }

        private static void OnObstacleChanged(Bounds area)
        {
            if (s_Current != null)
                s_RebuildWanted = true;
        }

        // Start of the fixed update: physics-reading jobs go out now and come back in BeforeSimulate.
        private static void OnScheduleReads()
        {
            s_Step++;
            CompletePaths(force: false);
            WatchArena();
            if (s_RebuildWanted && !s_OccupancyRunning && !s_ClearanceRunning && Time.time >= s_NextRebuild && s_Arena != null)
                StartOccupancy();
            ScheduleProbes();

            // Finish the world reads now, before any fixed update can destroy a shape or body under them (fracture,
            // destruction, bullets): reading a destroyed handle on a worker spams "called with an invalid argument".
            // They still run across the workers; results are picked up in BeforeSimulate as before.
            JobHandle.ScheduleBatchedJobs();
            using (s_CompleteReadsMarker.Auto())
            {
                if (s_OccupancyRunning)
                    s_OccupancyHandle.Complete();
                if (s_ProbesRunning)
                    s_ProbeHandle.Complete();
            }
        }

        // End of the fixed update, before the world steps: finish the physics readers.
        private static void OnBeforeSimulate()
        {
            if (s_OccupancyRunning)
            {
                s_OccupancyRunning = false;
                s_OccupancyHandle.Complete();
                s_ClearanceHandle = new NavClearanceJob
                {
                    CellSize = s_Building.CellSize,
                    Width = s_Building.Width,
                    Height = s_Building.Height,
                    Solid = s_Building.Solid,
                    Clearance = s_Building.Clearance,
                    HardClearance = s_Building.HardClearance,
                }.Schedule();
                s_ClearanceRunning = true;
                s_ClearanceFrame = Time.frameCount;
            }

            if (s_ProbesRunning)
            {
                s_ProbesRunning = false;
                s_ProbeHandle.Complete();
                for (int s = 0; s < s_Casting.Count; s++)
                {
                    NavProbeSet set = s_Casting[s];
                    for (int i = 0; i < set.Directions.Length; i++)
                    {
                        set.Free[i] = s_Free[set.Offset + i];
                        set.HardFree[i] = s_HardFree[set.Offset + i];
                    }
                    set.HasResults = true;
                }
                s_Casting.Clear();
            }
        }

        internal static void OnUpdate()
        {
            CompletePaths(force: false);
            if (s_ClearanceRunning && Time.frameCount > s_ClearanceFrame)
                FinishGrid();
        }

        internal static void OnLateUpdate()
        {
            if (s_Current == null)
                return;
            int scheduled = 0;
            while (s_QueuedPaths.Count > 0 && scheduled < k_MaxPathsPerFrame)
            {
                NavPathRequest request = s_QueuedPaths[0];
                s_QueuedPaths.RemoveAt(0);
                RunningPath running = s_PathPool.Count > 0 ? s_PathPool.Pop() : new RunningPath();
                if (!running.Result.IsCreated)
                    running.Result = new NativeList<float2>(32, Allocator.Persistent);
                if (!running.SoftLegs.IsCreated)
                    running.SoftLegs = new NativeList<byte>(32, Allocator.Persistent);
                running.Request = request;
                running.Frame = Time.frameCount;
                NavPlanOptions options = request.Options;
                running.Handle = new NavPathJob
                {
                    Grid = s_Current.View,
                    Start = request.Start,
                    Goal = request.RequestedGoal,
                    Required = request.Required,
                    MinRequired = options.MinRequired,
                    TightCost = options.TightCost,
                    AllowSoft = options.AllowSoft,
                    SoftCost = options.SoftCost,
                    GraceDistance = request.Grace,
                    SnapRadius = options.SnapRadius,
                    // A full search: a capped one gives up on the face of a long wall and parks the ship there.
                    MaxExpansions = s_Current.Width * s_Current.Height,
                    Waypoints = running.Result,
                    SoftLegs = running.SoftLegs,
                }.Schedule();
                s_Current.Readers = JobHandle.CombineDependencies(s_Current.Readers, running.Handle);
                s_RunningPaths.Add(running);
                scheduled++;
            }
            if (scheduled > 0)
                JobHandle.ScheduleBatchedJobs();
        }

        private static void CompletePaths(bool force)
        {
            for (int i = s_RunningPaths.Count - 1; i >= 0; i--)
            {
                RunningPath running = s_RunningPaths[i];
                if (!force && Time.frameCount <= running.Frame)
                    continue;
                running.Handle.Complete();
                NavPathRequest request = running.Request;
                request.Waypoints.Clear();
                request.SoftLegs.Clear();
                for (int w = 0; w < running.Result.Length; w++)
                {
                    request.Waypoints.Add(running.Result[w]);
                    request.SoftLegs.Add(w < running.SoftLegs.Length && running.SoftLegs[w] != 0);
                }
                request.Goal = request.RequestedGoal;
                request.CompletedTime = Time.time;
                request.Version++;
                request.IsPending = false;
                running.Request = null;
                s_RunningPaths.RemoveAt(i);
                s_PathPool.Push(running);
            }
        }

        private static void WatchArena()
        {
            if (s_Arena == null)
            {
                if (s_Current != null)
                {
                    // The level went away: drop its grid.
                    CompletePaths(force: true);
                    s_Current.Dispose();
                    s_Current = null;
                }
                if (Time.time < s_NextArenaSearch)
                    return;
                s_NextArenaSearch = Time.time + k_ArenaSearchInterval;
                s_Arena = Object.FindAnyObjectByType<ArenaBounds>();
                if (s_Arena != null)
                {
                    s_ArenaRadius = s_Arena.Radius;
                    s_RebuildWanted = true;
                    s_NextRebuild = 0f;
                    // Props stream in after the arena: rebuild a couple more times while the level settles.
                    s_SettleRebuilds = 3;
                }
                return;
            }

            // Arenas grow with the player count at match start.
            if (!Mathf.Approximately(s_Arena.Radius, s_ArenaRadius))
            {
                s_ArenaRadius = s_Arena.Radius;
                s_RebuildWanted = true;
            }
        }

        private static void StartOccupancy()
        {
            s_RebuildWanted = s_SettleRebuilds > 0;
            if (s_SettleRebuilds > 0)
                s_SettleRebuilds--;
            s_NextRebuild = Time.time + (s_RebuildWanted ? 2f : k_RebuildInterval);

            float radius = s_Arena.Radius;
            float2 centre = (Vector2)s_Arena.Center;
            float cellSize = Mathf.Max(k_MinCellSize, radius * 2f / Mathf.Sqrt(k_MaxCells));
            int size = Mathf.CeilToInt(radius * 2f / cellSize) + 2;

            s_Building?.Dispose();
            s_Building = new GridBuffers
            {
                Origin = centre - size * cellSize * 0.5f,
                CellSize = cellSize,
                Width = size,
                Height = size,
                Solid = new NativeArray<byte>(size * size, Allocator.Persistent),
                Clearance = new NativeArray<float>(size * size, Allocator.Persistent),
                HardClearance = new NativeArray<float>(size * size, Allocator.Persistent),
            };

            // Drifting props are on the grid, so keep it fresh while the level has any.
            s_RebuildWanted = true;
            var ships = ShipRegistry.All;
            if (s_ShipBodies.IsCreated && s_ShipBodies.Length != ships.Count)
                s_ShipBodies.Dispose();
            if (!s_ShipBodies.IsCreated)
                s_ShipBodies = new NativeArray<PhysicsBody>(ships.Count, Allocator.Persistent);
            for (int i = 0; i < ships.Count; i++)
            {
                var pose = ships[i] != null ? ships[i].GetComponent<PhysicsPose>() : null;
                s_ShipBodies[i] = pose != null ? pose.body : default;
            }

            s_OccupancyHandle = new NavOccupancyJob
            {
                MaxDynamicSpeed = k_MaxDynamicObstacleSpeed,
                Ships = s_ShipBodies,
                World = PhysicsStepper2D.World,
                Filter = PhysicsQuery.QueryFilter.defaultFilter,
                Origin = s_Building.Origin,
                CellSize = cellSize,
                Width = size,
                ArenaCentre = centre,
                ArenaRadius = radius,
                SoftRadius = s_SoftRadius,
                Solid = s_Building.Solid,
            }.Schedule(size * size, 64);
            s_OccupancyRunning = true;
        }

        private static void FinishGrid()
        {
            s_ClearanceRunning = false;
            s_ClearanceHandle.Complete();
            if (s_Current != null)
            {
                // Paths still reading the old grid must land before it goes.
                CompletePaths(force: true);
                s_Current.Dispose();
            }
            s_Current = s_Building;
            s_Building = null;
            GridTime = Time.time;
        }

        private static void ScheduleProbes()
        {
            int total = 0;
            for (int s = 0; s < s_Submitted.Count; s++)
                total += s_Submitted[s].Directions.Length;
            if (total == 0)
            {
                s_Submitted.Clear();
                return;
            }

            if (!s_Probes.IsCreated || s_Probes.Length < total)
            {
                if (s_Probes.IsCreated) s_Probes.Dispose();
                if (s_Free.IsCreated) s_Free.Dispose();
                if (s_HardFree.IsCreated) s_HardFree.Dispose();
                int capacity = Mathf.NextPowerOfTwo(total);
                s_Probes = new NativeArray<NavProbe>(capacity, Allocator.Persistent);
                s_Free = new NativeArray<float>(capacity, Allocator.Persistent);
                s_HardFree = new NativeArray<float>(capacity, Allocator.Persistent);
            }

            int offset = 0;
            for (int s = 0; s < s_Submitted.Count; s++)
            {
                NavProbeSet set = s_Submitted[s];
                set.Offset = offset;
                for (int i = 0; i < set.Directions.Length; i++)
                {
                    Vector2 direction = set.Directions[i];
                    set.SampledDirections[i] = direction;
                    s_Probes[offset + i] = new NavProbe
                    {
                        Origin = set.Origin,
                        Translation = direction,
                        Radius = set.Radius,
                        SoftRadius = set.SoftRadius,
                        IgnoreA = set.IgnoreA,
                        IgnoreB = set.IgnoreB,
                    };
                }
                offset += set.Directions.Length;
                s_Casting.Add(set);
            }
            s_Submitted.Clear();

            s_ProbeHandle = new NavProbeJob
            {
                World = PhysicsStepper2D.World,
                Filter = PhysicsQuery.QueryFilter.defaultFilter,
                Probes = s_Probes.GetSubArray(0, total),
                Free = s_Free.GetSubArray(0, total),
                HardFree = s_HardFree.GetSubArray(0, total),
            }.Schedule(total, 8);
            s_ProbesRunning = true;
        }
    }

    /// <summary>Gives <see cref="NavWorld"/> its per-frame hooks.</summary>
    [DefaultExecutionOrder(-10000)]
    [AddComponentMenu("")]
    internal sealed class NavWorldDriver : MonoBehaviour
    {
        private void Update() => NavWorld.OnUpdate();

        private void LateUpdate() => NavWorld.OnLateUpdate();
    }
}
