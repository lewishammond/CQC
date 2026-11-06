using System.Collections.Generic;
using CQC.Game.ExecutionOrder;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Destruction
{
    /// <summary>
    /// Applies finished destruction jobs each fixed update, for only the <see cref="DestructionObject"/>s that have
    /// some in flight. A level holds well over a thousand destructible rocks; giving each its own FixedUpdate cost
    /// a managed call per rock per step just to find nothing to do.
    /// </summary>
    [SchedulesJobs]
    [AutoStaticsCleanup]
    internal sealed partial class DestructionObjectTicker : MonoBehaviour
    {
        private static readonly List<DestructionObject> s_Scheduled = new();
        private static readonly List<DestructionObject> s_Ticking = new();
        private static DestructionObjectTicker s_Instance;

        internal static void Add(DestructionObject destruction)
        {
            if (!Application.isPlaying)
                return;

            if (s_Instance == null)
            {
                var ticker = new GameObject(nameof(DestructionObjectTicker)) { hideFlags = HideFlags.HideInHierarchy };
                DontDestroyOnLoad(ticker);
                s_Instance = ticker.AddComponent<DestructionObjectTicker>();
            }

            if (!s_Scheduled.Contains(destruction))
                s_Scheduled.Add(destruction);
        }

        internal static void Remove(DestructionObject destruction) => s_Scheduled.Remove(destruction);

        /// <summary>Fixed steps since the ticker started; paces deferred collider rebuilds.</summary>
        internal static int FixedStep { get; private set; }

        private void FixedUpdate()
        {
            FixedStep++;
            if (s_Scheduled.Count == 0)
                return;

            // Applying a hit can raise sever callbacks that schedule or remove other objects, so tick a copy.
            s_Ticking.AddRange(s_Scheduled);
            s_Scheduled.Clear();
            foreach (DestructionObject destruction in s_Ticking)
            {
                if (destruction == null || !destruction.isActiveAndEnabled)
                    continue;

                // Jobs still running wait for a later step rather than stalling this one.
                bool waiting = false;
                if (destruction.IsDestructionReady())
                    destruction.ApplyScheduledDestruction();
                else
                    waiting = true;

                // Chipped objects whose collider rebuild is deferred stay listed until it runs.
                waiting |= destruction.TickDeferredCollider();
                if (waiting && !s_Scheduled.Contains(destruction))
                    s_Scheduled.Add(destruction);
            }

            s_Ticking.Clear();
        }
    }
}
