using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Ship.Tuning
{
    /// <summary>One physics step of recorded flight, from the simulator or a real ship.</summary>
    [Serializable]
    public struct ShipFlightSample
    {
        public float time;
        public Vector2 position;
        public Vector2 velocity;
        public float heading;
        public float angularVelocity;
        public float energy01;
        public bool boosting;
        public bool dashing;

        public readonly float Speed => velocity.magnitude;
    }

    /// <summary>
    /// Flies a scenario through the exact runtime solver (<see cref="ShipFlightModel"/> and <see cref="ShipBoostMachine"/>)
    /// without a physics world, so the inspector can graph a profile instantly and tests can check it.
    /// Collisions aside, a real ship flying the same scenario should match these samples.
    /// </summary>
    internal static class ShipFlightSimulator
    {
        public const float DefaultDeltaTime = 0.02f;

        // Assets/Settings/PhysicsCoreSettings2D.asset simulates 4 substeps per step.
        private const int k_SubSteps = 4;
        private const float k_SubStepWeight = (k_SubSteps + 1f) / (2f * k_SubSteps);

        public static List<ShipFlightSample> Run(ShipMovementProfile profile, ShipFlightScenario scenario, float deltaTime = DefaultDeltaTime)
        {
            var samples = new List<ShipFlightSample>(Mathf.CeilToInt(scenario.Duration / deltaTime) + 1);
            Run(profile, scenario, deltaTime, samples);
            return samples;
        }

        public static void Run(ShipMovementProfile profile, ShipFlightScenario scenario, float deltaTime, List<ShipFlightSample> output)
        {
            output.Clear();
            ShipBoostTuning boostTuning = profile.CreateBoostTuning();
            ShipBoostMachine boost = ShipBoostMachine.Create(boostTuning);
            var state = new ShipFlightState();
            Vector2 position = Vector2.zero;
            Vector2 smoothedMove = Vector2.zero;

            int stepCount = Mathf.RoundToInt(scenario.Duration / deltaTime);
            for (int i = 0; i < stepCount; i++)
            {
                ShipFlightStep step = scenario.StepAt(i * deltaTime);
                Vector2 forward = ShipFlightModel.Forward(state.RotationDegrees);
                Vector2 dashDirection = ShipFlightModel.HasInput(step.move) ? step.move : forward;
                smoothedMove = ShipFlightModel.SmoothMoveInput(smoothedMove, step.move, profile.inputWindUp, deltaTime);
                boost.Step(step.boost, dashDirection, boostTuning, deltaTime);

                var input = new ShipFlightInput
                {
                    Rotation = step.aim,
                    Move = smoothedMove,
                    BoostMultiplier = boost.SpeedMultiplier(boostTuning),
                    DashActive = boost.IsDashing,
                    DashDirection = boost.DashDirection
                };

                ShipFlightCommand command = ShipFlightModel.Solve(state, input, profile.CreateTuning(step.flightAssist), deltaTime);

                // Matches the physics world: thrust is a force integrated over its substeps (semi-implicit Euler each),
                // so the step's average velocity sits slightly behind the end velocity.
                Vector2 thrustChange = command.LinearVelocity - command.BaseVelocity;
                position += (command.BaseVelocity + thrustChange * k_SubStepWeight) * deltaTime;
                state.LinearVelocity = command.LinearVelocity;
                state.AngularVelocity = command.AngularVelocity;
                state.RotationDegrees = Mathf.Repeat(state.RotationDegrees + state.AngularVelocity * deltaTime + 180f, 360f) - 180f;

                output.Add(new ShipFlightSample
                {
                    time = (i + 1) * deltaTime,
                    position = position,
                    velocity = state.LinearVelocity,
                    heading = state.RotationDegrees,
                    angularVelocity = state.AngularVelocity,
                    energy01 = boost.Energy01(boostTuning),
                    boosting = boost.IsBoosting,
                    dashing = boost.IsDashing
                });
            }
        }
    }
}
