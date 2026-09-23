using UnityEngine;

namespace CQC.Game.Ship
{
    internal struct ShipFlightTuning
    {
        public float TorqueStrength;
        public float AngularDamping;
        public float RotationDeadZone;
        public float MaxTorque;
        public float MaxAngularVelocity;
        public float AngularVelocityDeadZone;
        public float ThrustStrength;
        public float MaxSpeed;
        public float LinearDamping;
        public float LinearVelocityDeadZone;
        public float RotationalFlightAssistStrength;
        public float LinearFlightAssistStrength;
    }

    internal struct ShipFlightState
    {
        public float RotationDegrees;
        public Vector2 LinearVelocity;
        public float AngularVelocity;
    }

    internal struct ShipFlightInput
    {
        public Vector2 Rotation;
        public Vector2 Move;
        public float ThrustMultiplier;
        public float FacingDot;
    }

    internal struct ShipFlightCommand
    {
        public Vector2 Force;
        public float Torque;
        public Vector2 LinearVelocity;
        public float AngularVelocity;
        public Vector2 MoveDirection;
        public Vector2 LinearAssistForce;
        public float RotationalAssistTorque;
    }

    internal static class ShipFlightModel
    {
        private const float k_InputDeadZoneSqr = 0.0001f;

        internal static bool HasInput(Vector2 input) => input.sqrMagnitude > k_InputDeadZoneSqr;

        internal static Vector2 Forward(float rotationDegrees)
        {
            float radians = rotationDegrees * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians));
        }

        internal static ShipFlightCommand Solve(in ShipFlightState state, in ShipFlightInput input, in ShipFlightTuning tuning)
        {
            var command = new ShipFlightCommand
            {
                LinearVelocity = state.LinearVelocity,
                AngularVelocity = ClampAngularVelocity(state.AngularVelocity, tuning)
            };

            SolveRotation(state.RotationDegrees, input.Rotation, tuning, ref command);
            command.AngularVelocity = ClampAngularVelocity(command.AngularVelocity, tuning);
            SolveThrust(input, tuning, ref command);
            return command;
        }

        private static void SolveRotation(float rotationDegrees, Vector2 input, in ShipFlightTuning tuning, ref ShipFlightCommand command)
        {
            if (!HasInput(input))
            {
                ApplyRotationalBraking(tuning, ref command);
                return;
            }

            Vector2 desiredDirection = input.normalized;
            float desiredRotation = Mathf.Atan2(desiredDirection.y, desiredDirection.x) * Mathf.Rad2Deg - 90f;
            float rotationError = Mathf.DeltaAngle(rotationDegrees, desiredRotation);

            if (Mathf.Abs(rotationError) <= tuning.RotationDeadZone)
            {
                ApplyRotationalBraking(tuning, ref command);
                return;
            }

            float torque = rotationError * tuning.TorqueStrength;
            torque -= command.AngularVelocity * tuning.AngularDamping * tuning.RotationalFlightAssistStrength;
            command.Torque += Mathf.Clamp(torque, -tuning.MaxTorque, tuning.MaxTorque);
        }

        private static void ApplyRotationalBraking(in ShipFlightTuning tuning, ref ShipFlightCommand command)
        {
            if (Mathf.Abs(command.AngularVelocity) <= tuning.AngularVelocityDeadZone)
            {
                command.AngularVelocity = 0f;
                command.RotationalAssistTorque = 0f;
                return;
            }

            float assistTorque = Mathf.Clamp(
                -command.AngularVelocity * tuning.AngularDamping * tuning.RotationalFlightAssistStrength,
                -tuning.MaxTorque,
                tuning.MaxTorque);
            command.Torque += assistTorque;
            command.RotationalAssistTorque = assistTorque;
        }

        private static void SolveThrust(in ShipFlightInput input, in ShipFlightTuning tuning, ref ShipFlightCommand command)
        {
            if (HasInput(input.Move))
            {
                command.MoveDirection = input.Move.normalized;
                command.Force += command.MoveDirection * (tuning.ThrustStrength * input.Move.magnitude * input.ThrustMultiplier);
            }
            else
            {
                ApplyLinearBraking(tuning, ref command);
            }

            if (tuning.MaxSpeed > 0f && command.LinearVelocity.sqrMagnitude > tuning.MaxSpeed * tuning.MaxSpeed)
                command.LinearVelocity = command.LinearVelocity.normalized * tuning.MaxSpeed;
        }

        private static void ApplyLinearBraking(in ShipFlightTuning tuning, ref ShipFlightCommand command)
        {
            if (command.LinearVelocity.sqrMagnitude <= tuning.LinearVelocityDeadZone * tuning.LinearVelocityDeadZone)
            {
                command.LinearVelocity = Vector2.zero;
                command.LinearAssistForce = Vector2.zero;
                return;
            }

            Vector2 assistForce = -command.LinearVelocity * (tuning.LinearDamping * tuning.LinearFlightAssistStrength);
            command.Force += assistForce;
            command.LinearAssistForce = assistForce;
        }

        private static float ClampAngularVelocity(float angularVelocity, in ShipFlightTuning tuning)
        {
            return Mathf.Clamp(angularVelocity, -tuning.MaxAngularVelocity, tuning.MaxAngularVelocity);
        }
    }
}
