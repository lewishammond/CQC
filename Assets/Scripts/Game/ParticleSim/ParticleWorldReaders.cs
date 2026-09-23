using System.Collections.Generic;
using CQC.Game.Physics;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.ParticleSim
{
    /// <summary>Completes the particle jobs that query the physics world before the world is written in a physics step.</summary>
    [AutoStaticsCleanup]
    internal static partial class ParticleWorldReaders
    {
        private static readonly HashSet<Spawner> s_Spawners = new();
        private static readonly List<Spawner> s_Completing = new(32);
        private static bool s_Subscribed;

        internal static void Register(Spawner spawner)
        {
            if (!s_Subscribed)
            {
                PhysicsStepper2D.ScheduleReads += CompleteReaders;
                s_Subscribed = true;
            }

            s_Spawners.Add(spawner);
        }

        internal static void Unregister(Spawner spawner) => s_Spawners.Remove(spawner);

        private static void CompleteReaders()
        {
            s_Completing.Clear();
            s_Completing.AddRange(s_Spawners);
            foreach (Spawner spawner in s_Completing)
            {
                if (spawner != null)
                    spawner.CompleteSimulationBeforePhysicsStep();
            }
        }
    }
}
