using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Per-step flight stats, already converted to rates (u/s², 1/s). Built by <see cref="ShipMovementProfile.CreateTuning"/>.</summary>
    internal struct ShipFlightTuning
    {
        public bool FlightAssist;
        public bool FaceMoveWhenNotAiming;

        // Flight assist on
        public float TopSpeed;
        public float Acceleration;
        public float Deceleration;
        public float Grip;
        public float StrafeEfficiency;
        public float ReverseEfficiency;

        // Turning
        public float TurnStiffness;
        public float MaxTurnRate;

        // Flight assist off (drift)
        public float DriftAcceleration;
        public float DriftMaxSpeed;
        public float DriftDrag;

        // Boost / dash
        public float DashSpeed;
        public float OverspeedDeceleration;

        // Personality
        public float MomentumCarry;
        public float TurnSpeedPenalty;
        public float AccelCurve;
        public float BrakeCurve;
        public float PivotTurnMultiplier;
        public float HighSpeedTurnMultiplier;
        public float DriftSteering;
        public float DriftTurnMultiplier;
        public float DriftAssist;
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
        public float BoostMultiplier;
        public bool DashActive;
        public Vector2 DashDirection;
    }

    internal struct ShipFlightCommand
    {
        public Vector2 LinearVelocity;
        public float AngularVelocity;
        public Vector2 MoveDirection;
        public Vector2 LinearAssistForce;
        public float RotationalAssistTorque;
        public float Thrust01;
    }

    /// <summary>
    /// Arcade flight solver. Works in velocity space so every stat is in units/second and seconds:
    /// mass only matters for collisions, never for how a ship handles.
    /// </summary>
    internal static class ShipFlightModel
    {
        private const float k_InputDeadZoneSqr = 0.0001f;
        private const float k_StopEpsilon = 0.001f;

        // The physics engine caps how far a body may rotate in one step (~45°); stay under it so turns stay exact.
        private const float k_MaxDegreesPerStep = 40f;

        /// <summary>Stiffness for a critically damped spring that is within 5% of its target after <paramref name="settleTime"/>.</summary>
        internal static float StiffnessFromSettleTime(float settleTime) => 4.744f / Mathf.Max(0.01f, settleTime);

        internal static bool HasInput(Vector2 input) => input.sqrMagnitude > k_InputDeadZoneSqr;

        internal static Vector2 Forward(float rotationDegrees)
        {
            float radians = rotationDegrees * Mathf.Deg2Rad;
            return new Vector2(-Mathf.Sin(radians), Mathf.Cos(radians));
        }

        internal static float HeadingOf(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;

        /// <summary>Speed multiplier for moving at <paramref name="facingDot"/> to the nose: 1 forward, strafe at 0, reverse at -1.</summary>
        internal static float FacingEfficiency(float facingDot, float strafeEfficiency, float reverseEfficiency)
        {
            return facingDot >= 0f
                ? Mathf.Lerp(strafeEfficiency, 1f, facingDot)
                : Mathf.Lerp(strafeEfficiency, reverseEfficiency, -facingDot);
        }

        /// <summary>
        /// Rate multiplier for a speed ramp shaped by <paramref name="curve"/> (-1 builds up slowly, 0 linear, +1 punchy),
        /// normalised so the whole ramp takes about the same total time. <paramref name="progress"/> is 0 at the start of the ramp.
        /// </summary>
        internal static float RampRate(float progress, float curve)
        {
            if (Mathf.Abs(curve) < 0.001f)
                return 1f;
            float k = Mathf.Abs(curve) * 2f;
            float u = Mathf.Clamp01(progress);
            // Seconds-per-unit-speed density that integrates to 1 over the ramp; the rate is its inverse.
            float density = (k + 1f) * Mathf.Pow(curve > 0f ? u : 1f - u, k);
            return 1f / Mathf.Clamp(density, 0.25f, 4f);
        }

        /// <summary>Turn speed scaling from speed: pivots faster when nearly stopped, slower when flat out.</summary>
        internal static float TurnMultiplier(float speed, in ShipFlightTuning tuning)
        {
            float speed01 = tuning.TopSpeed > 0f ? Mathf.Clamp01(speed / tuning.TopSpeed) : 0f;
            float pivot = tuning.PivotTurnMultiplier > 0f ? Mathf.Lerp(tuning.PivotTurnMultiplier, 1f, Mathf.Clamp01(speed01 * 2f)) : 1f;
            float highSpeed = tuning.HighSpeedTurnMultiplier > 0f ? Mathf.Lerp(1f, tuning.HighSpeedTurnMultiplier, speed01) : 1f;
            float drift = !tuning.FlightAssist && tuning.DriftTurnMultiplier > 0f ? tuning.DriftTurnMultiplier : 1f;
            return pivot * highSpeed * drift;
        }

        /// <summary>Wind-up: eases the move stick toward its new value so heavy ships take a moment to respond.</summary>
        internal static Vector2 SmoothMoveInput(Vector2 current, Vector2 target, float windUpTime, float deltaTime)
        {
            if (windUpTime <= 0.0001f)
                return target;
            return Vector2.Lerp(current, target, 1f - Mathf.Exp(-deltaTime / windUpTime));
        }

        internal static ShipFlightCommand Solve(in ShipFlightState state, in ShipFlightInput input, in ShipFlightTuning tuning, float deltaTime)
        {
            var command = new ShipFlightCommand
            {
                LinearVelocity = state.LinearVelocity,
                AngularVelocity = state.AngularVelocity
            };

            if (deltaTime <= 0f)
                return command;

            SolveRotation(state, input, tuning, deltaTime, ref command);

            if (input.DashActive)
                SolveDash(input, tuning, ref command);
            else if (tuning.FlightAssist)
                SolveAssisted(state, input, tuning, deltaTime, ref command);
            else
                SolveDrift(state, input, tuning, deltaTime, ref command);

            float boost = Mathf.Max(1f, input.BoostMultiplier);
            float safetyCap = Mathf.Max(Mathf.Max(tuning.TopSpeed * boost, tuning.DriftMaxSpeed * boost), tuning.DashSpeed);
            if (safetyCap > 0f && command.LinearVelocity.sqrMagnitude > safetyCap * safetyCap)
                command.LinearVelocity = command.LinearVelocity.normalized * safetyCap;

            return command;
        }

        private static void SolveRotation(in ShipFlightState state, in ShipFlightInput input, in ShipFlightTuning tuning, float deltaTime, ref ShipFlightCommand command)
        {
            Vector2 aim = input.Rotation;
            if (!HasInput(aim) && tuning.FaceMoveWhenNotAiming)
                aim = input.DashActive ? input.DashDirection : input.Move;

            float omega = state.AngularVelocity;
            float error = 0f;
            if (HasInput(aim))
                error = Mathf.DeltaAngle(HeadingOf(aim), state.RotationDegrees);

            float turnMultiplier = TurnMultiplier(state.LinearVelocity.magnitude, tuning);
            float maxTurnRate = Mathf.Min(tuning.MaxTurnRate * turnMultiplier, k_MaxDegreesPerStep / deltaTime);

            // Implicit-Euler critically damped spring: unconditionally stable and free of ringing at any stiffness or
            // timestep, and it stays correct when the turn-rate cap held the previous step back.
            float k = tuning.TurnStiffness * turnMultiplier;
            float h = k * deltaTime;
            float newOmega = (omega - deltaTime * k * k * error) / (1f + 2f * h + h * h);

            if (maxTurnRate > 0f)
                newOmega = Mathf.Clamp(newOmega, -maxTurnRate, maxTurnRate);

            if (!HasInput(aim))
                command.RotationalAssistTorque = newOmega - omega;

            command.AngularVelocity = Mathf.Abs(newOmega) < k_StopEpsilon ? 0f : newOmega;
        }

        // A dash snaps velocity to the dash vector; afterwards the normal solver bleeds the excess off.
        private static void SolveDash(in ShipFlightInput input, in ShipFlightTuning tuning, ref ShipFlightCommand command)
        {
            command.MoveDirection = input.DashDirection;
            command.LinearVelocity = input.DashDirection * tuning.DashSpeed;
            command.Thrust01 = 1f;
        }

        private static void SolveAssisted(in ShipFlightState state, in ShipFlightInput input, in ShipFlightTuning tuning, float deltaTime, ref ShipFlightCommand command)
        {
            Vector2 velocity = command.LinearVelocity;
            float boost = Mathf.Max(1f, input.BoostMultiplier);

            if (!HasInput(input.Move))
            {
                float speed = velocity.magnitude;
                float rate = speed > tuning.TopSpeed
                    ? Mathf.Max(tuning.Deceleration, tuning.OverspeedDeceleration)
                    : tuning.Deceleration * RampRate(1f - speed / Mathf.Max(0.01f, tuning.TopSpeed), tuning.BrakeCurve);
                float newSpeed = Mathf.Max(0f, speed - rate * deltaTime);
                Vector2 braked = speed > k_StopEpsilon ? velocity * (newSpeed / speed) : Vector2.zero;
                command.LinearAssistForce = (braked - velocity) / deltaTime;
                command.LinearVelocity = braked;
                return;
            }

            float throttle = Mathf.Min(1f, input.Move.magnitude);
            Vector2 direction = input.Move / input.Move.magnitude;
            float facingDot = Vector2.Dot(Forward(state.RotationDegrees), direction);
            float turnLoad = tuning.MaxTurnRate > 0f ? Mathf.Clamp01(Mathf.Abs(command.AngularVelocity) / tuning.MaxTurnRate) : 0f;
            float targetSpeed = tuning.TopSpeed * throttle * boost
                * FacingEfficiency(facingDot, tuning.StrafeEfficiency, tuning.ReverseEfficiency)
                * (1f - tuning.TurnSpeedPenalty * turnLoad);

            command.MoveDirection = direction;
            command.Thrust01 = throttle;

            // Split velocity into the part along the stick and the sideways slide.
            float along = Vector2.Dot(velocity, direction);
            Vector2 side = velocity - direction * along;

            float alongRate;
            if (along < 0f)
                alongRate = tuning.Acceleration * tuning.Grip;
            else if (along < targetSpeed)
                alongRate = tuning.Acceleration * boost * RampRate(along / Mathf.Max(0.01f, tuning.TopSpeed * boost), tuning.AccelCurve);
            else
                alongRate = Mathf.Max(tuning.Deceleration, tuning.OverspeedDeceleration);

            along = Mathf.MoveTowards(along, targetSpeed, alongRate * deltaTime);

            float sideSpeed = side.magnitude;
            if (sideSpeed > k_StopEpsilon)
            {
                float newSide = Mathf.Max(0f, sideSpeed - tuning.Acceleration * tuning.Grip * deltaTime);
                side *= newSide / sideSpeed;

                // Carving: part of the cancelled sideways speed swings into the new direction instead of being lost.
                if (along >= 0f && tuning.MomentumCarry > 0f)
                    along = Mathf.Min(along + (sideSpeed - newSide) * tuning.MomentumCarry, Mathf.Max(targetSpeed, along));
            }

            Vector2 next = direction * along + side;
            command.LinearAssistForce = (next - velocity) / deltaTime;
            command.LinearVelocity = next;
        }

        private static void SolveDrift(in ShipFlightState state, in ShipFlightInput input, in ShipFlightTuning tuning, float deltaTime, ref ShipFlightCommand command)
        {
            Vector2 velocity = command.LinearVelocity;
            float boost = Mathf.Max(1f, input.BoostMultiplier);
            float cap = tuning.DriftMaxSpeed * boost;

            // Aim to thrust: the stick is a throttle, the nose picks the direction.
            if (HasInput(input.Move))
            {
                float throttle = Mathf.Min(1f, input.Move.magnitude);
                Vector2 forward = Forward(state.RotationDegrees);
                Vector2 thrusted = velocity + forward * (tuning.DriftAcceleration * boost * throttle * deltaTime);

                // Thrust can steer an at-cap ship but never push it past the cap.
                float limit = Mathf.Max(cap, velocity.magnitude);
                if (thrusted.sqrMagnitude > limit * limit)
                    thrusted = thrusted.normalized * limit;

                velocity = thrusted;
                command.MoveDirection = forward;
                command.Thrust01 = throttle;
            }

            Vector2 nose = Forward(state.RotationDegrees);
            float forwardSpeed = Vector2.Dot(velocity, nose);
            Vector2 lateral = velocity - nose * forwardSpeed;
            float lateralSpeed = lateral.magnitude;
            if (lateralSpeed > k_StopEpsilon)
            {
                float removed = 0f;

                // Steering authority: thrust swings the slide toward the nose, keeping its speed.
                if (HasInput(input.Move) && tuning.DriftSteering > 0f)
                {
                    float steer = Mathf.Min(lateralSpeed, tuning.DriftSteering * Mathf.Min(1f, input.Move.magnitude) * deltaTime);
                    removed += steer;
                    forwardSpeed += steer;
                }

                // Partial assist: bleeds sideways slide the way flight assist would, scaled down.
                if (tuning.DriftAssist > 0f)
                    removed += tuning.Acceleration * tuning.Grip * tuning.DriftAssist * deltaTime;

                lateral *= Mathf.Max(0f, lateralSpeed - removed) / lateralSpeed;
                velocity = nose * forwardSpeed + lateral;
            }

            if (tuning.DriftAssist > 0f && !HasInput(input.Move))
            {
                float coastSpeed = velocity.magnitude;
                if (coastSpeed > k_StopEpsilon)
                    velocity *= Mathf.Max(0f, coastSpeed - tuning.Deceleration * tuning.DriftAssist * deltaTime) / coastSpeed;
            }

            velocity *= Mathf.Max(0f, 1f - tuning.DriftDrag * deltaTime);

            float speed = velocity.magnitude;
            if (speed > cap)
            {
                float newSpeed = Mathf.Max(cap, speed - Mathf.Max(tuning.Deceleration, tuning.OverspeedDeceleration) * deltaTime);
                velocity *= newSpeed / speed;
            }

            command.LinearAssistForce = (velocity - command.LinearVelocity) / deltaTime;
            command.LinearVelocity = velocity;
        }
    }
}
