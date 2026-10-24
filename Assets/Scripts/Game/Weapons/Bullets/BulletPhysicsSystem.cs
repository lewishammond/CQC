using System.Collections.Generic;
using CQC.Game.Physics;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Weapons
{
    [AutoStaticsCleanup]
    internal static partial class BulletPhysicsSystem
    {
        private const int k_OverlapBatchSize = 16;

        // A bullet barely clear of its owner still begins a (speculative) contact with it on the next step, so the owner
        // stays ignored until the bullet has this much space. Bullets leave at 20+ units/s, so this costs about one step.
        private const float k_OwnerClearance = 0.1f;

        private static readonly HashSet<Bullet> s_Tracked = new();
        private static readonly List<Bullet> s_Checked = new();
        private static readonly List<Bullet> s_PendingReturns = new();
        [NoAutoStaticsCleanup] private static NativeArray<OwnerOverlapQuery> s_Queries;
        [NoAutoStaticsCleanup] private static NativeArray<bool> s_Overlaps;
        [NoAutoStaticsCleanup] private static JobHandle s_OverlapHandle;
        private static bool s_Subscribed;

        internal static void TrackOwnerOverlap(Bullet bullet)
        {
            EnsureSubscribed();
            s_Tracked.Add(bullet);
        }

        internal static void StopTrackingOwnerOverlap(Bullet bullet)
        {
            s_Tracked.Remove(bullet);
        }

        internal static void ReturnAfterCallbacks(Bullet bullet)
        {
            EnsureSubscribed();
            s_PendingReturns.Add(bullet);
        }

        [OnExitingPlayMode]
        private static void OnExitingPlayMode() => DiscardOwnerOverlaps();

        private static void EnsureSubscribed()
        {
            if (s_Subscribed)
                return;

            PhysicsStepper2D.ScheduleReads += ApplyOwnerOverlaps;
            PhysicsStepper2D.AfterSimulate += OnAfterSimulate;
            Application.quitting -= DiscardOwnerOverlaps;
            Application.quitting += DiscardOwnerOverlaps;
            s_Subscribed = true;
        }

        private static void OnAfterSimulate()
        {
            ReturnPendingBullets();
            ScheduleOwnerOverlaps();
        }

        private static void ReturnPendingBullets()
        {
            if (s_PendingReturns.Count == 0)
                return;

            Bullet[] returning = s_PendingReturns.ToArray();
            s_PendingReturns.Clear();

            foreach (Bullet bullet in returning)
            {
                if (bullet != null)
                    bullet.CompleteDeferredReturn();
            }
        }

        private static void ScheduleOwnerOverlaps()
        {
            DiscardOwnerOverlaps();
            s_Tracked.RemoveWhere(bullet => bullet == null);
            if (s_Tracked.Count == 0)
                return;

            s_Checked.AddRange(s_Tracked);
            s_Queries = new NativeArray<OwnerOverlapQuery>(s_Checked.Count, Allocator.Persistent);
            s_Overlaps = new NativeArray<bool>(s_Checked.Count, Allocator.Persistent);

            for (int i = 0; i < s_Checked.Count; i++)
            {
                s_Queries[i] = new OwnerOverlapQuery
                {
                    Shape = s_Checked[i].Shape,
                    Owner = s_Checked[i].OwnerBody,
                    Flight = s_Checked[i].Flight
                };
            }

            s_OverlapHandle = new OwnerOverlapJob
            {
                Queries = s_Queries,
                Overlaps = s_Overlaps
            }.Schedule(s_Checked.Count, k_OverlapBatchSize);
        }

        private static void ApplyOwnerOverlaps()
        {
            if (!s_Queries.IsCreated)
                return;

            s_OverlapHandle.Complete();
            for (int i = 0; i < s_Checked.Count; i++)
            {
                // A pooled bullet can be refired after its check was scheduled; that result is for its old flight.
                Bullet bullet = s_Checked[i];
                if (!s_Overlaps[i] && bullet != null && s_Tracked.Contains(bullet) && bullet.Flight == s_Queries[i].Flight)
                    bullet.RestoreOwnerCollisions();
            }

            DiscardOwnerOverlaps();
        }

        private static void DiscardOwnerOverlaps()
        {
            s_OverlapHandle.Complete();
            s_OverlapHandle = default;

            if (s_Queries.IsCreated)
                s_Queries.Dispose();

            if (s_Overlaps.IsCreated)
                s_Overlaps.Dispose();

            s_Checked.Clear();
        }

        private struct OwnerOverlapQuery
        {
            public PhysicsShape Shape;
            public PhysicsBody Owner;
            public int Flight;
        }

        [BurstCompile]
        private struct OwnerOverlapJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<OwnerOverlapQuery> Queries;
            [WriteOnly] public NativeArray<bool> Overlaps;

            public void Execute(int index)
            {
                OwnerOverlapQuery query = Queries[index];
                Overlaps[index] = query.Shape.isValid &&
                    query.Owner.isValid &&
                    query.Owner.enabled &&
                    query.Shape.Distance(query.Owner, true).distance <= k_OwnerClearance;
            }
        }
    }
}
