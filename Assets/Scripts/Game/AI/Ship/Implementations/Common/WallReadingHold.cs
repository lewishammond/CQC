using System.Runtime.CompilerServices;
using CQC.Game.AI.Utility.Runtime;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Release hysteresis for a velocity-based wall reading. Steering away from a wall changes the velocity, so the
    /// next along-travel cast misses and the reading drops to "no wall" one tick later; a utility's Commit Time lets go
    /// as soon as its score hits 0, so Avoid Walls flickered for a single tick and handed back to whatever flew us at
    /// the wall. Holding the last real reading for <see cref="HoldSeconds"/> lets the escape finish.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class WallReadingHold
    {
        /// <summary>Seconds a wall reading is kept after the cast stops seeing it (about Avoid Walls' Commit Time).</summary>
        public const float HoldSeconds = 0.5f;

        /// <summary>Per-agent memory of the last real reading.</summary>
        public sealed class Memory
        {
            public float Distance;
            public float Time = float.NegativeInfinity;
        }

        private static readonly ConditionalWeakTable<IUtilityAgent, Memory> s_Memory = new();
        [NoAutoStaticsCleanup] // Immutable factory.
        private static readonly ConditionalWeakTable<IUtilityAgent, Memory>.CreateValueCallback s_Create = _ => new Memory();

        /// <summary>The reading to report: <paramref name="raw"/> when it sees a wall, else the held one while fresh.</summary>
        public static float Apply(float raw, float noWall, float now, Memory memory, float holdSeconds = HoldSeconds)
        {
            if (raw < noWall)
            {
                memory.Distance = raw;
                memory.Time = now;
                return raw;
            }
            return now - memory.Time < holdSeconds ? memory.Distance : noWall;
        }

        /// <summary>The memory for <paramref name="agent"/>; allocates once per agent.</summary>
        public static Memory For(IUtilityAgent agent) => s_Memory.GetValue(agent, s_Create);
    }
}
