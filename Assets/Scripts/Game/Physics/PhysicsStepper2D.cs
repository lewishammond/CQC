using System;
using Unity.Jobs;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Physics
{
    /// <summary>Steps the default Physics Core world once per fixed update.</summary>
    [AutoStaticsCleanup]
    public static partial class PhysicsStepper2D
    {
        /// <summary>Raised first in each fixed update. Schedule jobs that read the world here.</summary>
        public static event Action ScheduleReads;

        /// <summary>Raised after all other fixed updates. Complete jobs that read the world and write their results here.</summary>
        public static event Action BeforeSimulate;

        /// <summary>Raised after the simulation and its callbacks.</summary>
        public static event Action AfterSimulate;

        public static PhysicsWorld World => PhysicsWorld.defaultWorld;

        public static void Step(float deltaTime)
        {
            BeginStep();
            EndStep(deltaTime);
        }

        internal static void BeginStep()
        {
            // Fixed-update code must see the real body poses, not this frame's interpolated drawing.
            RestoreTruePoses();
            ScheduleReads?.Invoke();
        }

        internal static void EndStep(float deltaTime)
        {
            BeforeSimulate?.Invoke();

            PhysicsWorld world = World;
            CaptureInterpolationStart(world);
            PhysicsWorld.CheckTransformChanges();
            world.Simulate(deltaTime);
            CaptureInterpolationEnd();

            AfterSimulate?.Invoke();

            // Contact callbacks and AfterSimulate schedule jobs that the next fixed update in the same frame completes.
            JobHandle.ScheduleBatchedJobs();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateStepper()
        {
            var stepper = new GameObject(nameof(PhysicsStepper2D))
            {
                hideFlags = HideFlags.HideInHierarchy
            };
            UnityEngine.Object.DontDestroyOnLoad(stepper);
            stepper.AddComponent<PhysicsStepBegin>();
            stepper.AddComponent<PhysicsStepEnd>();
            stepper.AddComponent<PhysicsInterpolationDraw>();
        }
    }

    [DefaultExecutionOrder(int.MinValue)]
    internal sealed class PhysicsStepBegin : MonoBehaviour
    {
        private void FixedUpdate() => PhysicsStepper2D.BeginStep();
    }

    [DefaultExecutionOrder(int.MaxValue)]
    internal sealed class PhysicsStepEnd : MonoBehaviour
    {
        private void FixedUpdate() => PhysicsStepper2D.EndStep(Time.fixedDeltaTime);
    }
}
