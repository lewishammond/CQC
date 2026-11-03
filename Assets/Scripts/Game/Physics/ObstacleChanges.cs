using System;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Physics
{
    /// <summary>
    /// Raised when a static or kinematic obstacle changes shape or disappears (a prop is carved, fractured or
    /// destroyed), so anything that baked the level's solid space (AI navigation) can refresh the area.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class ObstacleChanges
    {
        /// <summary>World-space bounds of the area that changed.</summary>
        public static event Action<Bounds> Changed;

        public static void Raise(Bounds area) => Changed?.Invoke(area);
    }
}
