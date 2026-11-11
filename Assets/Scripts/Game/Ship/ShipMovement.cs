using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    [RequireComponent(typeof(PhysicsPose))]
    public partial class ShipMovement : MonoBehaviour
    {
        [SerializeField] private PhysicsPose pose;

        [SerializeField] private ShipMovementProfile movementProfile;
        internal ShipMovementProfile MovementProfile => movementProfile;

        private bool m_FlightAssist;
        public bool FlightAssistOn => m_FlightAssist;

        private ShipStatModifiers m_Stats;
        private Vector2 m_RotationInput;
        private Vector2 m_SmoothedMove;
        private Engine[] m_Engines;

        // Impact stagger: a hit shows up as the body's velocity differing from what the engines asked for last step.
        private const float k_ImpactThreshold = 2.5f;
        private const float k_ImpactSpinThreshold = 30f;
        // Brake deceleration (u/s²) that fires support thrusters at full throttle.
        private const float k_FullBrakeAcceleration = 20f;
        // Spin-up (°/s²) treated as full support throttle when the profile turns with no authority limit.
        private const float k_FallbackTurnAuthority = 720f;
        // Spin rate (°/s) treated as full support throttle when the profile has no turn-rate cap.
        private const float k_FallbackTurnRate = 360f;
        private Vector2 m_ExpectedVelocity;
        private float m_ExpectedAngularVelocity;
        private bool m_WasKicked;
        private bool m_HasExpectedVelocity;
        private float m_StaggerTimer;

        /// <summary>0 = engines at full strength, 1 = just knocked by a hit.</summary>
        public float Stagger01 => movementProfile != null && movementProfile.impactStagger > 0f
            ? Mathf.Clamp01(m_StaggerTimer / movementProfile.impactStagger)
            : 0f;

        public float Speed => Body.isValid ? Body.linearVelocity.magnitude : 0f;

        public Vector2 Velocity => Body.isValid ? Body.linearVelocity : Vector2.zero;

        /// <summary>Cruise top speed from the movement profile with any buffs applied, or 0 when no profile is assigned.</summary>
        internal float TopSpeed => movementProfile != null ? Modified(ShipStat.TopSpeed, movementProfile.topSpeed) : 0f;

        internal PhysicsBody Body => pose != null ? pose.body : default;

        /// <summary>World centre of mass: the point the ship actually translates and rotates about.</summary>
        public Vector2 CenterOfMass => WorldCenterOfMass(Body);

        internal static Vector2 WorldCenterOfMass(PhysicsBody body)
        {
            if (!body.isValid)
                return Vector2.zero;
            float radians = body.rotation.degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            Vector2 local = body.localCenterOfMass;
            return body.position + new Vector2(local.x * cos - local.y * sin, local.x * sin + local.y * cos);
        }

        private void Awake()
        {
            if (pose == null)
            {
                pose = GetComponent<PhysicsPose>();
            }

            m_Health = GetComponentInParent<ShipHealth>();
            m_Stats = GetComponentInParent<ShipStatModifiers>();

            if (movementProfile == null)
            {
                Debug.LogError($"{nameof(ShipMovement)} on {name} requires a {nameof(ShipMovementProfile)}.", this);
                enabled = false;
                return;
            }

            m_FlightAssist = true;
            m_Engines = GetComponentsInChildren<Engine>(true);
            ResetDash();
        }

        /// <summary>Queues the input that the next physics step applies to the ship. Call once per fixed update.</summary>
        public void UpdateMovement(Vector2 rotationInput, Vector2 moveInput)
        {
            m_RotationInput = rotationInput;
            if (movementProfile != null)
                m_SmoothedMove = ShipFlightModel.SmoothMoveInput(m_SmoothedMove, moveInput, movementProfile.inputWindUp, Time.fixedDeltaTime);
            ShipPhysicsSystem.Submit(this);
        }

        /// <summary>Flight assist is always on in play; drift (off) is only for tests and the tuning simulator.</summary>
        public void SetFlightAssist(bool enabled)
        {
            m_FlightAssist = enabled;
        }

        /// <summary>Swaps the handling profile at runtime (tuning harness, ship-swap pickups).</summary>
        public void SetMovementProfile(ShipMovementProfile profile)
        {
            if (profile == null)
                return;
            movementProfile = profile;
            enabled = true;
            ResetFlightState();
            SubscribeToProfile();
            ApplyPresence();
        }

        /// <summary>Moves the ship to <paramref name="position"/> facing <paramref name="headingDegrees"/>, at rest.</summary>
        public void Teleport(Vector2 position, float headingDegrees)
        {
            PhysicsBody body = Body;
            if (body.isValid)
            {
                body.transform = new PhysicsTransform(position, PhysicsRotate.FromDegrees(headingDegrees));
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
            }

            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, headingDegrees));
            ResetFlightState();
        }

        /// <summary>Clears stick wind-up and hit stagger (respawns, harness resets).</summary>
        public void ResetFlightState()
        {
            m_SmoothedMove = Vector2.zero;
            m_HasExpectedVelocity = false;
            m_WasKicked = false;
            m_StaggerTimer = 0f;
            ResetDash();
        }

        internal bool TryCreateFlightRequest(out ShipFlightRequest request)
        {
            request = default;
            PhysicsBody body = Body;
            if (movementProfile == null || !body.isValid)
                return false;

            UpdateStagger(body, Time.fixedDeltaTime);
            StepDash(body, Time.fixedDeltaTime);

            var input = new ShipFlightInput
            {
                Rotation = m_RotationInput,
                Move = m_SmoothedMove,
                Stagger01 = Stagger01
            };

            if (ShipFlightModel.HasInput(m_SmoothedMove))
            {
                input.FacingDot = Vector2.Dot(ShipFlightModel.Forward(body.rotation.degrees), m_SmoothedMove.normalized);
                input.ThrustMultiplier = ShipFlightModel.FacingEfficiency(
                    input.FacingDot, movementProfile.strafeEfficiency, movementProfile.reverseEfficiency);
            }

            request = new ShipFlightRequest
            {
                Body = body,
                Input = input,
                Tuning = ApplyDash(ApplyStats(movementProfile.CreateTuning(m_FlightAssist))),
                DeltaTime = Time.fixedDeltaTime
            };
            return true;
        }

        // Speed buffs scale the profile's handling for this step.
        private ShipFlightTuning ApplyStats(ShipFlightTuning tuning)
        {
            if (m_Stats == null)
                return tuning;
            tuning.TopSpeed = m_Stats.Get(ShipStat.TopSpeed, tuning.TopSpeed);
            tuning.Acceleration = m_Stats.Get(ShipStat.Acceleration, tuning.Acceleration);
            tuning.DriftMaxSpeed = m_Stats.Get(ShipStat.DriftMaxSpeed, tuning.DriftMaxSpeed);
            return tuning;
        }

        private float Modified(ShipStat stat, float baseValue) => m_Stats != null ? m_Stats.Get(stat, baseValue) : baseValue;

        private void UpdateStagger(PhysicsBody body, float deltaTime)
        {
            m_StaggerTimer = Mathf.Max(0f, m_StaggerTimer - deltaTime);
            if (!m_HasExpectedVelocity)
                return;

            bool knocked = (body.linearVelocity - m_ExpectedVelocity).sqrMagnitude > k_ImpactThreshold * k_ImpactThreshold;
            float spinKick = body.angularVelocity - m_ExpectedAngularVelocity;
            bool spun = Mathf.Abs(spinKick) > k_ImpactSpinThreshold;
            bool wasKicked = m_WasKicked;
            m_WasKicked = knocked || spun;

            // Only a fresh hit counts: scraping along a wall nudges the hull every step and must not keep the engines
            // weakened or wind the spin up.
            if (!m_WasKicked || wasKicked)
                return;

            m_StaggerTimer = movementProfile.impactStagger;

            // Exaggerate the spin the physics gave the hull (same direction, so it still reads as the real hit);
            // the aim then has to wrestle the nose back with weakened engines.
            if (spun && movementProfile.impactSpin > 1f)
                body.angularVelocity = m_ExpectedAngularVelocity + spinKick * movementProfile.impactSpin;
        }

        internal void RecordFlight(in ShipFlightInput input, in ShipFlightCommand command)
        {
            m_ExpectedVelocity = command.LinearVelocity;
            m_ExpectedAngularVelocity = command.AngularVelocity;
            m_HasExpectedVelocity = true;
            DriveEngines(command);
            DebugRecordRotationalAssist(command.RotationalAssistTorque);
            DebugRecordLinearAssist(command.LinearAssistForce);
            DebugRecordMovement(command.MoveDirection, input.FacingDot, input.ThrustMultiplier);
        }

        private void DriveEngines(in ShipFlightCommand command)
        {
            if (m_Engines == null || m_Engines.Length == 0)
                return;

            // Main nozzles only show the forward share of the thrust; sideways and backwards motion is left to the support
            // thrusters, so a pure strafe never lights the mains.
            PhysicsBody body = Body;
            float forwardDot = body.isValid ? Vector2.Dot(command.MoveDirection, ShipFlightModel.Forward(body.rotation.degrees)) : 1f;
            float throttle = command.Thrust01 * Mathf.Clamp01(forwardDot);

            // Support thrusters answer the rest of the motion: whatever push or spin-up the solver asked for this step.
            Vector2 linearDemand = SupportLinearDemand(command);
            // Dashing: the thrusters that push sideways fire flat out for the whole burst.
            if (IsDashing && body.isValid)
                linearDemand = DashRight(body.rotation.degrees) * m_LastDashSide;
            float spinDemand = SupportSpinDemand(body, command);
            Vector2 centerOfMass = WorldCenterOfMass(body);

            foreach (Engine engine in m_Engines)
            {
                if (engine == null)
                    continue;

                if (engine.Role == Engine.EngineRole.Main)
                {
                    engine.SetThrottle(throttle);
                    continue;
                }

                Vector2 leverArm = (Vector2)engine.transform.position - centerOfMass;
                engine.SetThrottle(EngineFlameMath.SupportThrottle(engine.ThrustDirection, leverArm, linearDemand,
                    spinDemand, engine.FiresForMovement, engine.FiresForRotation));
            }
        }

        // Thrusting: along the stick at the stick's strength. Coasting with assist on: the brake push, scaled by how hard.
        private static Vector2 SupportLinearDemand(in ShipFlightCommand command)
        {
            if (command.Thrust01 > 0f && command.MoveDirection != Vector2.zero)
                return command.MoveDirection.normalized * command.Thrust01;

            float brake = command.LinearAssistForce.magnitude;
            return brake > 0.001f
                ? command.LinearAssistForce / brake * Mathf.Clamp01(brake / k_FullBrakeAcceleration)
                : Vector2.zero;
        }

        // Spin the thrusters should show (-1..1, + = counter-clockwise): the spin-up this step as a fraction of the most the
        // engines can change spin in one step, plus the spin being held as a fraction of the top turn rate. So they fire
        // through the whole turn, and counter-fire when the ship brakes its spin hard.
        private float SupportSpinDemand(PhysicsBody body, in ShipFlightCommand command)
        {
            if (!body.isValid)
                return 0f;

            ShipFlightTuning tuning = movementProfile.CreateTuning(m_FlightAssist);
            float fullSpinUp = (tuning.TurnAuthority > 0f ? tuning.TurnAuthority : k_FallbackTurnAuthority) * Time.fixedDeltaTime;
            float spinUp = (command.AngularVelocity - body.angularVelocity) / fullSpinUp;
            float spinning = command.AngularVelocity / (tuning.MaxTurnRate > 0f ? tuning.MaxTurnRate : k_FallbackTurnRate);
            return Mathf.Clamp(spinUp + spinning, -1f, 1f);
        }

        partial void DebugRecordMovement(Vector2 direction, float facingDot, float assistAmount);
        partial void DebugRecordLinearAssist(Vector2 force);
        partial void DebugRecordRotationalAssist(float torque);

    }
}
