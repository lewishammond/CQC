using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Props.Hill
{
    /// <summary>
    /// Runs King of the Hill's hill selection over every <see cref="HillZone"/>: which one is current, its activation
    /// delay, and (Random) when it moves. A game mode rule sets it up with <see cref="Configure"/> when it binds, starts
    /// it with <see cref="Begin"/> when play begins and drops it with <see cref="ClearConfiguration"/>. Without a mode
    /// (debug scenes) it stays unconfigured and every hill is live on its own.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class HillRotation
    {
        private static readonly HillCycle s_Cycle = new();
        private static readonly List<int> s_Indices = new();
        private static bool s_Configured;
        private static bool s_Begun;
        private static int s_Seed;

        /// <summary>Raised after the current hill changes (picked, moved, or cleared), with the new one or null.</summary>
        public static event Action<HillZone> CurrentChanged;

        /// <summary>Whether a game mode has set the selection (<see cref="Configure"/>).</summary>
        public static bool IsConfigured => s_Configured;

        /// <summary>Whether play has begun and a hill has been picked (if the level has any).</summary>
        public static bool HasBegun => s_Begun;

        public static HillSelection Selection => s_Cycle.Selection;
        public static float MoveAfterSeconds => s_Cycle.MoveAfterSeconds;
        public static float ActivationDelay => s_Cycle.ActivationDelay;

        /// <summary>The current hill (pending or live), or null.</summary>
        public static HillZone Current => s_Begun ? HillZone.Find(s_Cycle.CurrentIndex) : null;

        /// <summary>True while the current hill is still locked.</summary>
        public static bool IsPending => s_Begun && s_Cycle.IsPending;

        /// <summary>0 = just picked, 1 = live.</summary>
        public static float ActivationProgress => s_Cycle.ActivationProgress;

        /// <summary>Seconds before a pending hill goes live; 0 once live.</summary>
        public static float ActivationRemaining => s_Cycle.ActivationRemaining;

        /// <summary>Share of the current hill's life left before it moves; -1 when it never moves (Fixed, or one hill).</summary>
        public static float LifeLeft01 => s_Begun ? s_Cycle.LifeLeft01 : -1f;

        /// <summary>
        /// Sets how hills are picked for every hill, now and spawned later, and hides them until <see cref="Begin"/>.
        /// <paramref name="seed"/> 0 picks at random; any other value repeats the same order (tests, simulations).
        /// </summary>
        public static void Configure(HillSelection selection, float moveAfterSeconds, float activationDelay, int seed = 0)
        {
            s_Configured = true;
            s_Begun = false;
            s_Seed = seed;
            s_Cycle.Clear();
            s_Cycle.Configure(selection, moveAfterSeconds, activationDelay);
            var all = HillZone.All;
            for (int i = 0; i < all.Count; i++)
                all[i].RefreshFromRotation();
            CurrentChanged?.Invoke(null);
        }

        /// <summary>Picks the first hill and starts its activation delay. Call when play begins.</summary>
        public static void Begin()
        {
            if (!s_Configured)
                return;
            s_Begun = true;
            s_Indices.Clear();
            var all = HillZone.All;
            for (int i = 0; i < all.Count; i++)
                s_Indices.Add(all[i].Index);
            Apply(s_Cycle.Begin(s_Indices, s_Seed != 0 ? new Random(s_Seed) : new Random()));
        }

        /// <summary>Forgets the mode's selection. Game modes call this when they unbind.</summary>
        public static void ClearConfiguration()
        {
            s_Configured = false;
            s_Begun = false;
            s_Cycle.Clear();
            CurrentChanged?.Invoke(null);
        }

        /// <summary>Whether <paramref name="zone"/> is the hill the rotation has picked (pending or live).</summary>
        public static bool IsCurrent(HillZone zone) => s_Begun && zone != null && zone.Index == s_Cycle.CurrentIndex;

        /// <summary>A hill joined after play began (spawned late): pick one if none was found at the start.</summary>
        internal static void OnZoneEnabled(HillZone zone)
        {
            if (!s_Begun)
                return;
            if (!s_Cycle.HasHill)
                Begin();
            else
                zone.RefreshFromRotation();
        }

        /// <summary>
        /// One physics step of the current hill. <paramref name="heldSeconds"/> is how long it was held (one scorer
        /// alone inside) this step. Ignored for any other hill.
        /// </summary>
        internal static void Step(HillZone zone, float deltaTime, float heldSeconds)
        {
            if (!IsCurrent(zone))
                return;
            Apply(s_Cycle.Step(deltaTime, heldSeconds));
        }

        private static void Apply(HillCycleChange change)
        {
            if (change == HillCycleChange.None)
                return;

            if ((change & HillCycleChange.Moved) != 0) {
                HillZone previous = HillZone.Find(s_Cycle.PreviousIndex);
                if (previous != null)
                    previous.Close();
            }

            HillZone current = HillZone.Find(s_Cycle.CurrentIndex);
            if (current != null) {
                if ((change & HillCycleChange.Activated) != 0)
                    current.Open();
                if ((change & HillCycleChange.Live) != 0)
                    current.GoLive();
            }

            if ((change & (HillCycleChange.Moved | HillCycleChange.Activated)) != 0)
                CurrentChanged?.Invoke(current);
        }
    }
}
