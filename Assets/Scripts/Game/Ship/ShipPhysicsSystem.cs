using System.Collections.Generic;
using CQC.Game.Physics;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Scripting.LifecycleManagement;
using Unity.U2D.Physics;

namespace CQC.Game.Ship
{
    [AutoStaticsCleanup]
    internal static partial class ShipPhysicsSystem
    {
        private static readonly List<ShipMovement> s_PendingShips = new();
        private static bool s_Subscribed;

        internal static void Submit(ShipMovement ship)
        {
            if (!s_Subscribed)
            {
                PhysicsStepper2D.BeforeSimulate += ApplyPendingFlight;
                s_Subscribed = true;
            }

            if (!s_PendingShips.Contains(ship))
                s_PendingShips.Add(ship);
        }

        private static void ApplyPendingFlight()
        {
            if (s_PendingShips.Count == 0)
                return;

            var requests = new NativeList<ShipFlightRequest>(s_PendingShips.Count, Allocator.TempJob);
            var ships = new List<ShipMovement>(s_PendingShips.Count);
            foreach (ShipMovement ship in s_PendingShips)
            {
                if (ship != null && ship.TryCreateFlightRequest(out ShipFlightRequest request))
                {
                    requests.Add(request);
                    ships.Add(ship);
                }
            }

            s_PendingShips.Clear();

            var commands = new NativeArray<ShipFlightCommand>(requests.Length, Allocator.TempJob);
            new ShipFlightJob
            {
                Requests = requests.AsArray(),
                Commands = commands
            }.Schedule(requests.Length, 1).Complete();

            WriteCommands(requests, commands, ships);

            requests.Dispose();
            commands.Dispose();
        }

        // Thrust goes in as a force (mass × engine acceleration), so it sums with impacts and other pushes inside the
        // step instead of overwriting them. Mass cancels out of handling here; the profile's mass influence and engine
        // authority decide how heavy a ship feels. Spin is written directly: the solver already limits how fast it changes.
        private static void WriteCommands(NativeList<ShipFlightRequest> requests, NativeArray<ShipFlightCommand> commands, List<ShipMovement> ships)
        {
            var velocities = new NativeArray<PhysicsBody.BatchVelocity>(commands.Length, Allocator.Temp);
            var forces = new NativeArray<PhysicsBody.BatchForce>(commands.Length, Allocator.Temp);

            for (int i = 0; i < commands.Length; i++)
            {
                PhysicsBody body = requests[i].Body;
                ShipFlightCommand command = commands[i];

                velocities[i] = new PhysicsBody.BatchVelocity(body)
                {
                    linearVelocity = command.BaseVelocity,
                    angularVelocity = command.AngularVelocity
                };

                var force = new PhysicsBody.BatchForce(body);
                force.ApplyForceToCenter(command.LinearAcceleration * body.massConfiguration.mass);
                forces[i] = force;

                ships[i].RecordFlight(requests[i].Input, command);
            }

            PhysicsBody.SetBatchVelocity(velocities);
            PhysicsBody.SetBatchForce(forces);
            velocities.Dispose();
            forces.Dispose();
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct ShipFlightJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<ShipFlightRequest> Requests;
            [WriteOnly] public NativeArray<ShipFlightCommand> Commands;

            public void Execute(int index)
            {
                ShipFlightRequest request = Requests[index];
                PhysicsBody body = request.Body;
                var state = new ShipFlightState
                {
                    RotationDegrees = body.rotation.degrees,
                    LinearVelocity = body.linearVelocity,
                    AngularVelocity = body.angularVelocity
                };

                Commands[index] = ShipFlightModel.Solve(state, request.Input, request.Tuning, request.DeltaTime);
            }
        }
    }

    internal struct ShipFlightRequest
    {
        public PhysicsBody Body;
        public ShipFlightInput Input;
        public ShipFlightTuning Tuning;
        public float DeltaTime;
    }
}
