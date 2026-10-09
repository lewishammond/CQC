using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Per-step flight stats, already converted to rates (u/s², 1/s). Built by <see cref="ShipMovementProfile.CreateTuning"/>.</summary>
    internal struct ShipFlightTuning
    {
        public bool FlightAssist;

        // Engine authority: the most the engines can change velocity (u/s²) and spin (°/s²) per second.
        // 0 = unlimited. Collisions and overspeed have to be fought off at these rates.
        public float ThrustAuthority;
        public float TurnAuthority;
        public float StaggerAuthority;

        // Flight assist on
        public float TopSpeed;
        public float Acceleration;
        /// <summary>Assist drag (1/s): thrust against it reaches 90% of top speed in Accel Time.</summary>
        public float Drag;
        public float StopTime;
        public float Deceleration;
        public float Grip;
        public float StrafeEfficiency;
        public float ReverseEfficiency;

        // Turning
        public float TurnStiffness;
        public float TurnDamping;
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
        /// <summary>0 = engines at full authority, 1 = just knocked back by a hit.</summary>
        public float Stagger01;
    }

    internal struct ShipFlightCommand
    {
        /// <summary>Velocity snapped onto the body before the step (dash, safety cap); usually the body's own velocity.</summary>
        public Vector2 BaseVelocity;
        /// <summary>Velocity the ship should have after the step, if nothing hits it.</summary>
        public Vector2 LinearVelocity;
        public float AngularVelocity;
        /// <summary>Acceleration the engines apply this step (u/s²); the physics system turns it into a force.</summary>
        public Vector2 LinearAcceleration;
        public Vector2 MoveDirection;
        public Vector2 LinearAssistForce;
        public float RotationalAssistTorque;
        public float Thrust01;
    }

    /// <summary>
    /// Arcade flight solver. The pilot layer works out the velocity and heading the ship wants; the engine layer then
    /// chases them with finite thrust and turn authority, so hits, overspeed and big turns take real time to recover from.
    /// </summary>
    internal static class ShipFlightModel
    {
        private const float k_InputDeadZoneSqr = 0.0001f;
        private const float k_StopEpsilon = 0.001f;

        // The physics engine caps how far a body may rotate in one step (~45°); stay under it so turns stay exact.
        private const float k_MaxDegreesPerStep = 40f;

        // Overshoot planned into a big turn at zero damping; scaled down by Turn Damping.
        private const float k_SwingDegrees = 12f;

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
            float boost = Mathf.Max(1f, input.BoostMultiplier);
            float safetyCap = Mathf.Max(Mathf.Max(tuning.TopSpeed * boost, tuning.DriftMaxSpeed * boost), tuning.DashSpeed);

            // Hard limits snap the velocity before the step; everything else is pushed by the engines during it.
            ShipFlightState start = state;
            if (safetyCap > 0f && start.LinearVelocity.sqrMagnitude > safetyCap * safetyCap)
                start.LinearVelocity = start.LinearVelocity.normalized * safetyCap;

            var command = new ShipFlightCommand
            {
                BaseVelocity = start.LinearVelocity,
                LinearVelocity = start.LinearVelocity,
                AngularVelocity = start.AngularVelocity
            };

            if (deltaTime <= 0f)
                return command;

            SolveRotation(start, input, tuning, deltaTime, ref command);

            if (input.DashActive)
                SolveDash(input, tuning, ref command);
            else
            {
                if (tuning.FlightAssist)
                    SolveAssisted(start, input, tuning, deltaTime, ref command);
                else
                    SolveDrift(start, input, tuning, deltaTime, ref command);
                ApplyThrustAuthority(start, input, tuning, deltaTime, ref command);
            }

            if (safetyCap > 0f && command.LinearVelocity.sqrMagnitude > safetyCap * safetyCap)
                command.LinearVelocity = command.LinearVelocity.normalized * safetyCap;

            command.LinearAcceleration = (command.LinearVelocity - command.BaseVelocity) / deltaTime;
            return command;
        }

        /// <summary>Authority multiplier while staggered: drops to <see cref="ShipFlightTuning.StaggerAuthority"/> right after a hit.</summary>
        internal static float AuthorityScale(float stagger01, in ShipFlightTuning tuning) =>
            Mathf.Lerp(1f, Mathf.Clamp01(tuning.StaggerAuthority), Mathf.Clamp01(stagger01));

        // Engines can only change velocity so fast: the pilot's wish is reached over several steps.
        private static void ApplyThrustAuthority(in ShipFlightState state, in ShipFlightInput input, in ShipFlightTuning tuning, float deltaTime, ref ShipFlightCommand command)
        {
            if (tuning.ThrustAuthority <= 0f)
                return;

            Vector2 change = command.LinearVelocity - state.LinearVelocity;
            float maxChange = tuning.ThrustAuthority * Mathf.Max(1f, input.BoostMultiplier) * AuthorityScale(input.Stagger01, tuning) * deltaTime;
            if (change.sqrMagnitude > maxChange * maxChange)
                command.LinearVelocity = state.LinearVelocity + change.normalized * maxChange;
            command.LinearAssistForce = (command.LinearVelocity - state.LinearVelocity) / deltaTime;
        }

        private static void SolveRotation(in ShipFlightState state, in ShipFlightInput input, in ShipFlightTuning tuning, float deltaTime, ref ShipFlightCommand command)
        {
            // Only the aim stick turns the ship: moving never rotates it.
            Vector2 aim = input.Rotation;
            float omega = state.AngularVelocity;
            float error = 0f;
            if (HasInput(aim))
                error = Mathf.DeltaAngle(HeadingOf(aim), state.RotationDegrees);

            float turnMultiplier = TurnMultiplier(state.LinearVelocity.magnitude, tuning);
            float maxTurnRate = Mathf.Min(tuning.MaxTurnRate * turnMultiplier, k_MaxDegreesPerStep / deltaTime);

            // Implicit-Euler damped spring: stable at any stiffness or timestep. Damping below 1 lets the nose swing past
            // the aim a little before settling, like the old torque-driven turning.
            float k = tuning.TurnStiffness * turnMultiplier;
            float zeta = tuning.TurnDamping > 0f ? tuning.TurnDamping : 1f;
            float h = k * deltaTime;
            float newOmega = (omega - deltaTime * k * k * error) / (1f + 2f * zeta * h + h * h);

            // Turn authority: spin builds up and bleeds off at a finite rate, so big turns swing instead of snapping.
            if (tuning.TurnAuthority > 0f)
            {
                float turnAuthority = tuning.TurnAuthority * turnMultiplier * AuthorityScale(input.Stagger01, tuning);

                // Never spin toward the aim faster than the engines can stop in time, plus a planned swing past it that
                // grows as damping drops, so big rate-capped turns land with a controlled overshoot instead of sailing past.
                if (HasInput(aim) && Mathf.Abs(error) > 0f)
                {
                    float toward = -Mathf.Sign(error);
                    float swing = (1f - zeta) * k_SwingDegrees;
                    float stoppable = Mathf.Sqrt(2f * turnAuthority * (Mathf.Abs(error) + swing));
                    if (newOmega * toward > stoppable)
                        newOmega = toward * stoppable;
                }

                float maxChange = turnAuthority * deltaTime;
                newOmega = Mathf.Clamp(newOmega, omega - maxChange, omega + maxChange);
            }

            // The cap limits what the engines can spin up to, not spin from a hit: that has to be fought off.
            if (maxTurnRate > 0f)
            {
                float cap = Mathf.Min(Mathf.Max(maxTurnRate, Mathf.Abs(omega)), k_MaxDegreesPerStep / deltaTime);
                newOmega = Mathf.Clamp(newOmega, -cap, cap);
            }

            if (!HasInput(aim))
                command.RotationalAssistTorque = newOmega - omega;

            command.AngularVelocity = Mathf.Abs(newOmega) < k_StopEpsilon ? 0f : newOmega;
        }

        // A dash snaps velocity to the dash vector; afterwards the normal solver bleeds the excess off.
        private static void SolveDash(in ShipFlightInput input, in ShipFlightTuning tuning, ref ShipFlightCommand command)
        {
            command.MoveDirection = input.DashDirection;
            command.BaseVelocity = input.DashDirection * tuning.DashSpeed;
            command.LinearVelocity = command.BaseVelocity;
            command.Thrust01 = 1f;
        }

        // Flight assist on: thrust against assist drag. Speed builds and fades exponentially, the old velocity carries
        // through direction changes (the ship arcs instead of snapping onto the stick), and a stabiliser damps the slide.
        private static void SolveAssisted(in ShipFlightState state, in ShipFlightInput input, in ShipFlightTuning tuning, float deltaTime, ref ShipFlightCommand command)
        {
            Vector2 velocity = command.LinearVelocity;
            float boost = Mathf.Max(1f, input.BoostMultiplier);
            float authority = AuthorityScale(input.Stagger01, tuning);

            if (!HasInput(input.Move))
            {
                // Brakes: a drag part plus a constant part, sized so a ship at top speed stops in exactly Stop Time.
                // Brake Style shifts the mix: slam (mostly drag, hard then easing) or glide (mostly constant).
                float speed = velocity.magnitude;
                float ratio = Mathf.Pow(2f, 1f + Mathf.Clamp(tuning.BrakeCurve, -1f, 1f));
                float k = ratio / Mathf.Max(0.01f, tuning.StopTime);
                float c = k * tuning.TopSpeed / (Mathf.Exp(ratio) - 1f);
                float newSpeed = Mathf.Max(0f, speed - (k * speed + c) * authority * deltaTime);
                Vector2 braked = speed > k_StopEpsilon ? velocity * (newSpeed / speed) : Vector2.zero;
                command.LinearAssistForce = (braked - velocity) / deltaTime;
                command.LinearVelocity = braked;
                return;
            }

            float throttle = Mathf.Min(1f, input.Move.magnitude);
            Vector2 direction = input.Move / input.Move.magnitude;
            float facingDot = Vector2.Dot(Forward(state.RotationDegrees), direction);
            float turnLoad = tuning.MaxTurnRate > 0f ? Mathf.Clamp01(Mathf.Abs(command.AngularVelocity) / tuning.MaxTurnRate) : 0f;
            float terminalSpeed = tuning.TopSpeed * throttle * boost
                * FacingEfficiency(facingDot, tuning.StrafeEfficiency, tuning.ReverseEfficiency)
                * (1f - tuning.TurnSpeedPenalty * turnLoad);

            command.MoveDirection = direction;
            command.Thrust01 = throttle;

            float along = Vector2.Dot(velocity, direction);
            Vector2 side = velocity - direction * along;

            // Thrust T against drag k settles at T/k: exact exponential approach to the terminal speed.
            // Launch shape tilts the drag: punchy pulls harder early and eases late; build-up the reverse.
            float progress = Mathf.Clamp01(Mathf.Max(0f, along) / Mathf.Max(0.01f, tuning.TopSpeed * boost));
            float drag = tuning.Drag * (1f + 0.5f * Mathf.Clamp(tuning.AccelCurve, -1f, 1f) * (1f - 2f * progress)) * authority;
            // Flying against the stick, grippy ships (grip above 1) bite harder than drag alone.
            float alongDrag = along < 0f ? drag * Mathf.Max(1f, tuning.Grip) : drag;
            along = terminalSpeed + (along - terminalSpeed) * Mathf.Exp(-alongDrag * deltaTime);

            // Overspeed after a dash bleeds back over Dash Recover Time rather than waiting on drag.
            if (along > terminalSpeed && tuning.OverspeedDeceleration > 0f)
                along = Mathf.Max(terminalSpeed, along - tuning.OverspeedDeceleration * authority * deltaTime);

            // Sideways slide fades at Grip × drag: below 1 the ship holds its old momentum through a direction change.
            // Momentum Carry swings part of what fades into the new heading.
            float sideSpeed = side.magnitude;
            if (sideSpeed > k_StopEpsilon)
            {
                float newSide = sideSpeed * Mathf.Exp(-drag * tuning.Grip * deltaTime);
                side *= newSide / sideSpeed;
                if (along >= 0f && tuning.MomentumCarry > 0f)
                    along = Mathf.Min(along + (sideSpeed - newSide) * tuning.MomentumCarry, Mathf.Max(terminalSpeed, along));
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

            // Thrust pushes along the stick; the main engine is strongest when the nose points that way.
            if (HasInput(input.Move))
            {
                float throttle = Mathf.Min(1f, input.Move.magnitude);
                Vector2 direction = input.Move / input.Move.magnitude;
                float efficiency = FacingEfficiency(Vector2.Dot(Forward(state.RotationDegrees), direction), tuning.StrafeEfficiency, tuning.ReverseEfficiency);
                Vector2 thrusted = velocity + direction * (tuning.DriftAcceleration * boost * throttle * efficiency * deltaTime);

                // Thrust can steer an at-cap ship but never push it past the cap.
                float limit = Mathf.Max(cap, velocity.magnitude);
                if (thrusted.sqrMagnitude > limit * limit)
                    thrusted = thrusted.normalized * limit;

                velocity = thrusted;
                command.MoveDirection = direction;
                command.Thrust01 = throttle;

                float along = Vector2.Dot(velocity, direction);
                Vector2 lateral = velocity - direction * along;
                float lateralSpeed = lateral.magnitude;
                if (lateralSpeed > k_StopEpsilon)
                {
                    // Steering authority swings the slide toward the thrust, keeping its speed; partial assist bleeds it.
                    float steer = Mathf.Min(lateralSpeed, tuning.DriftSteering * throttle * deltaTime);
                    float removed = steer + tuning.Acceleration * tuning.Grip * tuning.DriftAssist * deltaTime;
                    along += steer;
                    lateral *= Mathf.Max(0f, lateralSpeed - removed) / lateralSpeed;
                    velocity = direction * along + lateral;
                }
            }
            else if (tuning.DriftAssist > 0f)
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
