using System.Collections.Generic;
using CQC.Game.Physics;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Props
{
    /// <summary>
    /// Spins every <see cref="AsteroidSpin"/> and decides how each one writes its Transform, keeping per-rock work out
    /// of managed code. A level holds over a thousand rocks and every one turns every step.
    /// <list type="bullet">
    /// <item>At the start of the fixed update a Burst job, running on workers alongside the other fixed updates,
    /// checks each rock against every camera's view (grown by a margin so a rock is caught up before it can come on
    /// screen). Off-screen rocks write nothing; their bodies keep spinning, so collisions stay exact. Rocks in view
    /// write their current pose natively, and only rocks that have been knocked into motion are interpolated, since
    /// interpolation is done per body in managed code (<see cref="PhysicsStepper2D"/>) and a slow spin doesn't need
    /// it.</item>
    /// <item>Just before the simulation a second Burst job works out new angular velocities and one batch call writes
    /// them. A rock turning at its spin keeps it between steps, so each step only refreshes a share of the rocks;
    /// ones that have been knocked are eased back every step.</item>
    /// </list>
    /// </summary>
    [AutoStaticsCleanup]
    internal static partial class AsteroidSpinSystem
    {
        internal struct SpinParams
        {
            public float BaseSpin;  // degrees per second, signed
            public float Wobble;    // 0..1 share of BaseSpin the speed swings by
            public float Frequency; // radians per second
            public float Phase;     // radians
        }

        /// <summary>What a camera can see: a world-space box and the layers it draws.</summary>
        internal struct View
        {
            public float2 Min;
            public float2 Max;
            public int CullingMask;
        }

        // How quickly (per second) a knocked dynamic body eases back to its spin.
        private const float DynamicRecovery = 2f;

        // Each step refreshes the spin of one in SpinShares rocks (a power of two).
        private const int SpinShares = 8;
        // A dynamic rock this far off its spin (degrees/s) has been knocked and is eased back every step.
        private const float KnockedSpin = 5f;

        // A dynamic rock moving faster than this (units/s, or degrees/s turning) is interpolated; it goes back to
        // writing its current pose below half of it.
        private const float MovingSpeed = 1f;
        private const float MovingTurn = 90f;

        // How a rock writes its Transform.
        internal const byte Hidden = 0, Shown = 1, Moving = 2;

        // Views grow by this share of their larger half-size, plus ViewPadding world units, so a rock's Transform
        // is caught up before it can scroll on screen.
        private const float ViewMargin = 0.25f;
        private const float ViewPadding = 4f;

        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_CullingMarker = new("AsteroidSpinSystem.ApplyCulling");
        [NoAutoStaticsCleanup] private static readonly ProfilerMarker s_SpinMarker = new("AsteroidSpinSystem.Spin");

        // Spinners whose body has not been created yet.
        private static readonly List<AsteroidSpin> s_Pending = new();
        // Spinning, in the same order as the native arrays below.
        private static readonly List<AsteroidSpin> s_Active = new();
        private static Camera[] s_Cameras = new Camera[8];
        private static bool s_Subscribed;
        private static float s_Time;
        private static int s_Step;
        private static bool s_Scheduled;
        [NoAutoStaticsCleanup] private static JobHandle s_Handle;

        [NoAutoStaticsCleanup] private static NativeList<PhysicsBody> s_Bodies;
        [NoAutoStaticsCleanup] private static NativeList<SpinParams> s_Spins;
        [NoAutoStaticsCleanup] private static NativeList<float> s_Radii;
        [NoAutoStaticsCleanup] private static NativeList<int> s_LayerBits;
        // 1 = can be knocked about (dynamic, and interpolated while moving).
        [NoAutoStaticsCleanup] private static NativeList<byte> s_CanMove;
        // Hidden, Shown or Moving.
        [NoAutoStaticsCleanup] private static NativeList<byte> s_WriteState;
        [NoAutoStaticsCleanup] private static NativeList<PhysicsBody.BatchVelocity> s_Velocities;
        [NoAutoStaticsCleanup] private static NativeList<View> s_Views;
        [NoAutoStaticsCleanup] private static NativeList<int> s_Changed;
        [NoAutoStaticsCleanup] private static NativeList<int> s_Invalid;

        internal static void Register(AsteroidSpin spinner)
        {
            if (!s_Subscribed)
            {
                PhysicsStepper2D.ScheduleReads += ScheduleCulling;
                PhysicsStepper2D.BeforeSimulate += Spin;
                s_Subscribed = true;
            }

            if (spinner.SystemIndex < 0 && !s_Pending.Contains(spinner))
                s_Pending.Add(spinner);
        }

        internal static void Unregister(AsteroidSpin spinner)
        {
            // The job in flight indexes the arrays this is about to reorder.
            ApplyCulling();

            if (spinner.SystemIndex >= 0)
                RemoveActive(spinner.SystemIndex);
            else
                s_Pending.Remove(spinner);

            if (s_Active.Count == 0 && s_Pending.Count == 0)
                DisposeArrays();
        }

        [OnExitingPlayMode]
        private static void OnExitingPlayMode()
        {
            s_Handle.Complete();
            s_Scheduled = false;
            DisposeArrays();
        }

        private static void ScheduleCulling()
        {
            ApplyCulling();
            ActivatePending();
            int count = s_Active.Count;
            if (count == 0)
                return;

            bool cull = GatherViews();
            s_Changed.Clear();
            s_Invalid.Clear();
            if (s_Changed.Capacity < count)
                s_Changed.Capacity = count;
            if (s_Invalid.Capacity < count)
                s_Invalid.Capacity = count;

            s_Handle = new CullJob
            {
                Bodies = s_Bodies.AsArray(),
                Radii = s_Radii.AsArray(),
                LayerBits = s_LayerBits.AsArray(),
                CanMove = s_CanMove.AsArray(),
                Views = s_Views.AsArray(),
                Cull = cull,
                WriteState = s_WriteState.AsArray(),
                Changed = s_Changed.AsParallelWriter(),
                Invalid = s_Invalid.AsParallelWriter()
            }.Schedule(count, 64);
            s_Scheduled = true;
            JobHandle.ScheduleBatchedJobs();
        }

        private static void ApplyCulling()
        {
            if (!s_Scheduled)
                return;

            using var _ = s_CullingMarker.Auto();
            s_Scheduled = false;
            s_Handle.Complete();
            ApplyWriteStateChanges();
            DeactivateInvalid();
        }

        private static void Spin()
        {
            ApplyCulling();
            float deltaTime = Time.fixedDeltaTime;
            s_Time += deltaTime;
            s_Step++;
            int count = s_Active.Count;
            if (count == 0)
                return;

            using var _ = s_SpinMarker.Auto();
            s_Velocities.Clear();
            if (s_Velocities.Capacity < count)
                s_Velocities.Capacity = count;

            new SpinJob
            {
                Bodies = s_Bodies.AsArray(),
                Spins = s_Spins.AsArray(),
                Share = s_Step & (SpinShares - 1),
                Time = s_Time,
                Recovery = 1f - math.exp(-DynamicRecovery * deltaTime),
                DeltaTime = deltaTime,
                Velocities = s_Velocities.AsParallelWriter()
            }.Run(count);

            if (s_Velocities.Length > 0)
                PhysicsBody.SetBatchVelocity(s_Velocities.AsArray());
        }

        // Rocks coming into view get their Transform caught up first; the rest just switch how they write.
        private static void ApplyWriteStateChanges()
        {
            foreach (int index in s_Changed)
            {
                PhysicsBody body = s_Bodies[index];
                byte state = s_WriteState[index];
                if (state == Hidden)
                {
                    body.transformWriteMode = PhysicsBody.TransformWriteMode.Off;
                    continue;
                }

                if (body.transformWriteMode == PhysicsBody.TransformWriteMode.Off)
                    PhysicsTransformSync.WriteTransform(body);

                body.transformWriteMode = state == Moving
                    ? s_Active[index].ShownWriteMode
                    : PhysicsBody.TransformWriteMode.Current;
            }
        }

        /// <summary>
        /// Fills <see cref="s_Views"/> with what each enabled camera sees of the rock plane (z = 0). Returns false
        /// when that can't be worked out (no camera, or one looking at the horizon), and every rock then writes.
        /// </summary>
        private static bool GatherViews()
        {
            s_Views.Clear();
            if (Camera.allCamerasCount > s_Cameras.Length)
                s_Cameras = new Camera[Mathf.NextPowerOfTwo(Camera.allCamerasCount)];

            int cameraCount = Camera.GetAllCameras(s_Cameras);
            for (int i = 0; i < cameraCount; i++)
            {
                Camera camera = s_Cameras[i];
                if (!TryGetPlaneView(camera, out float2 min, out float2 max))
                    return false;

                float2 margin = math.cmax(max - min) * 0.5f * ViewMargin + ViewPadding;
                s_Views.Add(new View { Min = min - margin, Max = max + margin, CullingMask = camera.cullingMask });
            }

            return cameraCount > 0;
        }

        // The box on the z = 0 plane covering where the camera's four corner rays land.
        private static bool TryGetPlaneView(Camera camera, out float2 min, out float2 max)
        {
            min = new float2(float.MaxValue);
            max = new float2(float.MinValue);
            for (int corner = 0; corner < 4; corner++)
            {
                Ray ray = camera.ViewportPointToRay(new Vector3(corner & 1, corner >> 1, 0f));
                if (Mathf.Abs(ray.direction.z) < 1e-4f)
                    return false;

                float distance = -ray.origin.z / ray.direction.z;
                if (distance < 0f)
                    return false;

                Vector3 point = ray.GetPoint(distance);
                min = math.min(min, new float2(point.x, point.y));
                max = math.max(max, new float2(point.x, point.y));
            }

            return true;
        }

        private static void ActivatePending()
        {
            for (int i = s_Pending.Count - 1; i >= 0; i--)
            {
                AsteroidSpin spinner = s_Pending[i];
                if (spinner == null)
                {
                    s_Pending.RemoveAt(i);
                    continue;
                }

                if (!spinner.TryPrepareBody(out PhysicsBody body))
                    continue;

                s_Pending.RemoveAt(i);
                EnsureArrays();
                spinner.SystemIndex = s_Active.Count;
                s_Active.Add(spinner);
                s_Bodies.Add(body);
                s_Spins.Add(spinner.Params);
                s_Radii.Add(spinner.CullRadius);
                s_LayerBits.Add(1 << spinner.gameObject.layer);
                s_CanMove.Add(spinner.ShownWriteMode == PhysicsBody.TransformWriteMode.Interpolate ? (byte)1 : (byte)0);
                // Bodies start not writing; the first step turns on the ones in view.
                s_WriteState.Add(Hidden);
            }
        }

        // A body that went away (its pose was rebuilt) goes back to pending until it has a new one.
        private static void DeactivateInvalid()
        {
            if (s_Invalid.Length == 0)
                return;

            // Highest first, so each swap-back removal leaves the lower indices in place.
            s_Invalid.Sort();
            for (int i = s_Invalid.Length - 1; i >= 0; i--)
            {
                AsteroidSpin spinner = s_Active[s_Invalid[i]];
                RemoveActive(s_Invalid[i]);
                if (spinner != null && spinner.isActiveAndEnabled)
                    s_Pending.Add(spinner);
            }
        }

        private static void RemoveActive(int index)
        {
            int last = s_Active.Count - 1;
            s_Active[index].SystemIndex = -1;
            if (index != last)
            {
                s_Active[index] = s_Active[last];
                s_Active[index].SystemIndex = index;
            }

            s_Active.RemoveAt(last);
            s_Bodies.RemoveAtSwapBack(index);
            s_Spins.RemoveAtSwapBack(index);
            s_Radii.RemoveAtSwapBack(index);
            s_LayerBits.RemoveAtSwapBack(index);
            s_CanMove.RemoveAtSwapBack(index);
            s_WriteState.RemoveAtSwapBack(index);
        }

        private static void EnsureArrays()
        {
            if (s_Bodies.IsCreated)
                return;

            s_Bodies = new NativeList<PhysicsBody>(Allocator.Persistent);
            s_Spins = new NativeList<SpinParams>(Allocator.Persistent);
            s_Radii = new NativeList<float>(Allocator.Persistent);
            s_LayerBits = new NativeList<int>(Allocator.Persistent);
            s_CanMove = new NativeList<byte>(Allocator.Persistent);
            s_WriteState = new NativeList<byte>(Allocator.Persistent);
            s_Velocities = new NativeList<PhysicsBody.BatchVelocity>(Allocator.Persistent);
            s_Views = new NativeList<View>(Allocator.Persistent);
            s_Changed = new NativeList<int>(Allocator.Persistent);
            s_Invalid = new NativeList<int>(Allocator.Persistent);
        }

        private static void DisposeArrays()
        {
            if (!s_Bodies.IsCreated)
                return;

            s_Handle.Complete();
            s_Scheduled = false;

            foreach (AsteroidSpin spinner in s_Active)
            {
                if (spinner != null)
                    spinner.SystemIndex = -1;
            }

            s_Active.Clear();
            s_Bodies.Dispose();
            s_Spins.Dispose();
            s_Radii.Dispose();
            s_LayerBits.Dispose();
            s_CanMove.Dispose();
            s_WriteState.Dispose();
            s_Velocities.Dispose();
            s_Views.Dispose();
            s_Changed.Dispose();
            s_Invalid.Dispose();
        }

        /// <summary>Angular velocity (degrees/s) of one spinner at <paramref name="time"/> seconds.</summary>
        internal static float SpinAt(in SpinParams spin, float time) =>
            spin.BaseSpin * (1f + spin.Wobble * math.sin(spin.Frequency * time + spin.Phase));

        /// <summary>Whether a rock of <paramref name="radius"/> at <paramref name="position"/> is in <paramref name="view"/>.</summary>
        internal static bool InView(in View view, float2 position, float radius) =>
            math.all(position + radius >= view.Min) && math.all(position - radius <= view.Max);

        /// <summary>
        /// How a rock should write its Transform: not at all off-screen, its current pose on screen, and interpolated
        /// on screen while it has been knocked into motion (<paramref name="canMove"/>). <paramref name="previous"/>
        /// gives hysteresis, so a rock slowing through the threshold doesn't flicker between modes.
        /// </summary>
        internal static byte WriteStateFor(bool seen, bool canMove, float speed, float turn, byte previous)
        {
            if (!seen)
                return Hidden;
            if (!canMove)
                return Shown;

            float scale = previous == Moving ? 0.5f : 1f;
            return speed > MovingSpeed * scale || math.abs(turn) > MovingTurn * scale ? Moving : Shown;
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct CullJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<PhysicsBody> Bodies;
            [ReadOnly] public NativeArray<float> Radii;
            [ReadOnly] public NativeArray<int> LayerBits;
            [ReadOnly] public NativeArray<byte> CanMove;
            [ReadOnly] public NativeArray<View> Views;
            public bool Cull;
            public NativeArray<byte> WriteState;
            public NativeList<int>.ParallelWriter Changed;
            public NativeList<int>.ParallelWriter Invalid;

            public void Execute(int index)
            {
                PhysicsBody body = Bodies[index];
                if (!body.isValid)
                {
                    Invalid.AddNoResize(index);
                    return;
                }

                bool canMove = CanMove[index] != 0;
                bool seen = !Cull || IsSeen(index, body.position);
                byte previous = WriteState[index];
                byte state = WriteStateFor(
                    seen,
                    canMove,
                    canMove ? math.length((float2)body.linearVelocity) : 0f,
                    canMove ? body.angularVelocity : 0f,
                    previous);
                if (state != previous)
                {
                    WriteState[index] = state;
                    Changed.AddNoResize(index);
                }
            }

            private bool IsSeen(int index, float2 position)
            {
                float radius = Radii[index];
                int layerBit = LayerBits[index];
                for (int i = 0; i < Views.Length; i++)
                {
                    View view = Views[i];
                    if ((view.CullingMask & layerBit) != 0 && InView(view, position, radius))
                        return true;
                }

                return false;
            }
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct SpinJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<PhysicsBody> Bodies;
            [ReadOnly] public NativeArray<SpinParams> Spins;
            public int Share;
            public float Time;
            public float Recovery;
            public float DeltaTime;
            public NativeList<PhysicsBody.BatchVelocity>.ParallelWriter Velocities;

            public void Execute(int index)
            {
                PhysicsBody body = Bodies[index];
                if (!body.isValid)
                    return;

                float target = SpinAt(Spins[index], Time);
                bool myShare = (index & (SpinShares - 1)) == Share;
                if (body.type == PhysicsBody.BodyType.Kinematic)
                {
                    // Kinematic rocks stay put and turn exactly; the velocity holds until it is next refreshed.
                    if (myShare)
                        Velocities.AddNoResize(new PhysicsBody.BatchVelocity(body) { linearVelocity = default, angularVelocity = target });
                    return;
                }

                float angularVelocity = body.angularVelocity;
                if (!myShare && math.abs(angularVelocity - target) < KnockedSpin)
                    return;

                Velocities.AddNoResize(new PhysicsBody.BatchVelocity(body)
                {
                    // Dynamic rocks keep their drift and ease back to the spin.
                    linearVelocity = body.linearVelocity,
                    // The step's angular damping would otherwise hold them below their spin.
                    angularVelocity = math.lerp(angularVelocity, target, Recovery) * (1f + DeltaTime * body.angularDamping)
                });
            }
        }
    }
}
